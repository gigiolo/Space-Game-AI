using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BreakInfinity;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

[TestFixture]
public class CampaignBalanceVerificationTests
{
    private const string CoreSystemsPrefabPath = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";

    [Test]
    public void Test01_ResearchRosterAndCorePrefabIntegrity()
    {
        string[] deprecatedOff = new[]
        {
            "Assets/Resources/ResearchData/11_res_t3_off.asset",
            "Assets/Resources/ResearchData/23_res_t6_off.asset",
            "Assets/Resources/ResearchData/31_res_t8_off.asset",
            "Assets/Resources/ResearchData/43_res_t11_off.asset",
            "Assets/Resources/ResearchData/55_res_t14_off.asset",
        };
        foreach (string path in deprecatedOff)
        {
            Assert.IsFalse(File.Exists(path), $"Asset offline deprecato ancora presente: {path}");
        }

        ResearchDefinition[] loaded = Resources.LoadAll<ResearchDefinition>("ResearchData");
        Assert.IsNotNull(loaded);
        Assert.AreEqual(52, loaded.Length, "Il database ResearchData deve contenere esattamente 52 ricerche.");

        foreach (var def in loaded)
        {
            Assert.IsNotNull(def);
            Assert.AreNotEqual(ResearchTarget.StorageCapacity, def.target, $"Ricerca offline/storage residua trovata: {def.id}");
            Assert.IsNotNull(def.icon, $"Icona mancante per ricerca '{def.id}'.");
            AssertNoMojibake(def.id, $"Research {def.name}.id");
            AssertNoMojibake(def.title, $"Research {def.name}.title");
            AssertNoMojibake(def.description, $"Research {def.name}.description");
        }

        var coolingResearches = loaded.Where(r => r.target == ResearchTarget.CoolingCapacity).OrderBy(r => r.tier).ToList();
        Assert.AreEqual(5, coolingResearches.Count, "Devono esistere esattamente 5 ricerche CoolingCapacity.");
        CollectionAssert.AreEqual(new[] { 1, 3, 6, 8, 11 }, coolingResearches.Select(c => c.tier).ToArray(),
            "Le 5 ricerche CoolingCapacity devono trovarsi nei Tier 1, 3, 6, 8, 11.");
        foreach (var c in coolingResearches)
        {
            Assert.AreEqual(ResearchType.Additive, c.type, $"{c.id} deve avere type Additive");
            Assert.Greater(c.bonusValue, 0.0, $"{c.id} deve avere bonusValue > 0");
        }

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(CoreSystemsPrefabPath);
        Assert.IsNotNull(prefabRoot, $"Impossibile aprire {CoreSystemsPrefabPath}");
        try
        {
            GameManager gm = prefabRoot.GetComponentInChildren<GameManager>(true);
            Assert.IsNotNull(gm, "GameManager mancante in Core_Systems.prefab");
            Assert.AreEqual(0.07, gm.initialLogisticsCap.ToDouble(), 0.001, "initialLogisticsCap deve essere 0.07 in Core_Systems.prefab");
            Assert.AreEqual(0.5, gm.BaseAutoGrowthSpeed, 0.0001, "BaseAutoGrowthSpeed deve essere 0.5 in Core_Systems.prefab");
            Assert.AreEqual(6.0f, gm.mainLoopTimeExpectedHours, 0.001f, "mainLoopTimeExpectedHours deve essere 6.0f");
            Assert.AreEqual(0.5, gm.offlineProductionRatio, 0.0001, "offlineProductionRatio non deve essere alterato (0.5)");
            Assert.AreEqual(7200.0, gm.baseMaxOfflineSeconds, 0.1, "baseMaxOfflineSeconds non deve essere alterato (7200)");

            ResearchManager rm = prefabRoot.GetComponentInChildren<ResearchManager>(true);
            Assert.IsNotNull(rm, "ResearchManager mancante in Core_Systems.prefab");
            Assert.IsNotNull(rm.researchDatabase);
            Assert.AreEqual(52, rm.researchDatabase.Count, "ResearchManager.researchDatabase su Core_Systems.prefab deve avere 52 voci.");
            Assert.IsFalse(rm.researchDatabase.Any(r => r == null), "ResearchManager.researchDatabase non deve avere voci nulle.");

            Assert.IsNotNull(rm.tierRequirements);
            Assert.AreEqual(13, rm.tierRequirements.Count, "tierRequirements deve coprire i Tier 2..14.");
            int prevReq = 0;
            int cumulativeMaxLevels = 0;
            for (int t = 2; t <= 14; t++)
            {
                cumulativeMaxLevels += loaded.Where(r => r.tier == t - 1).Sum(r => r.maxLevel);
                var req = rm.tierRequirements.FirstOrDefault(x => x != null && x.tierLevel == t);
                Assert.IsNotNull(req, $"Manca TierRequirement per Tier {t}");
                Assert.Greater(req.requiredTotalUpgrades, prevReq, $"TierRequirement T{t} non strettamente crescente");
                Assert.Less(req.requiredTotalUpgrades, cumulativeMaxLevels,
                    $"TierRequirement T{t} ({req.requiredTotalUpgrades}) supera i livelli massimi accumulabili fino a T{t - 1} ({cumulativeMaxLevels}).");
                prevReq = req.requiredTotalUpgrades;
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    [Test]
    public void Test02_MonotonicCostCurveAndClickPowerCalibration()
    {
        List<ResearchDefinition> researches = Resources.LoadAll<ResearchDefinition>("ResearchData")
            .Where(r => r != null)
            .OrderBy(r => r.tier)
            .ThenBy(r => r.name, StringComparer.Ordinal)
            .ToList();

        Assert.AreEqual(52, researches.Count);

        List<string> failures = GameSimulationTool.CheckTierMonotonicity(researches);
        Assert.IsEmpty(failures, "Violazioni di monotonia nella curva costi:\n" + string.Join("\n", failures));

        var tier14 = researches.Where(r => r.tier == 14).ToList();
        Assert.AreEqual(3, tier14.Count, "Il Tier 14 deve avere 3 ricerche milestone (52, 53, 54).");
        foreach (var r in tier14)
        {
            Assert.AreEqual(5, r.maxLevel, $"{r.id} maxLevel atteso 5");
            Assert.AreEqual(3.20f, r.costFactor, 0.001f, $"{r.id} costFactor atteso 3.2");
            Assert.GreaterOrEqual(r.baseCost, new BigDouble(2, 36), $"{r.id} baseCost deve essere >= 2e36");
        }

        var t9Log = researches.FirstOrDefault(r => r.id == "34_res_t9_log");
        Assert.IsNotNull(t9Log);
        Assert.GreaterOrEqual(t9Log.maxLevel, 50, "34_res_t9_log deve avere maxLevel >= 50.");

        double maxClickBonus = researches
            .Where(r => r.target == ResearchTarget.ClickPower && r.type == ResearchType.Additive)
            .Sum(r => r.bonusValue * r.maxLevel);
        double maxTotalMultiplier = 3.0 + maxClickBonus;
        Assert.That(maxTotalMultiplier, Is.InRange(6.0, 8.5),
            $"SafeZoneMaxMultiplier endgame ({maxTotalMultiplier:F2}x) deve rientrare nel target ~6x-8x (atteso ~7.5x).");
    }

    [Test]
    public void Test03_UniversalSectorsAlignedToCampaignScale()
    {
        var expected = MasterBalanceApplierTool.GetSectorPresets();
        Assert.AreEqual(15, expected.Length);

        var loaded = Resources.LoadAll<SectorTargetSO>("Sectors/Universal");
        Assert.AreEqual(15, loaded.Length, "Devono esistere esattamente 15 settori in Resources/Sectors/Universal.");

        foreach (var e in expected)
        {
            var sec = loaded.FirstOrDefault(s => s != null && s.id == e.id);
            Assert.IsNotNull(sec, $"Settore {e.id} non trovato.");
            AssertNoMojibake(sec.id, $"Sector {e.id}.id");
            AssertNoMojibake(sec.targetName, $"Sector {e.id}.targetName");
            AssertNoMojibake(sec.description, $"Sector {e.id}.description");

            Assert.IsTrue(BigDouble.TryParse(sec.fixedEnergyCost, out BigDouble actualScan), $"{e.id}.fixedEnergyCost non valido: '{sec.fixedEnergyCost}'");
            Assert.IsTrue(BigDouble.TryParse(e.fixedEnergyCost, out BigDouble expectedScan));
            Assert.AreEqual(1.0, (actualScan / expectedScan).ToDouble(), 1e-4, $"{e.id}.fixedEnergyCost");

            BigDouble actualCol = sec.GetColonizationEnergyCost();
            Assert.IsTrue(BigDouble.TryParse(e.colonizationEnergyCost, out BigDouble expectedCol));
            Assert.AreEqual(1.0, (actualCol / expectedCol).ToDouble(), 1e-4, $"{e.id}.colonizationEnergyCost");

            Assert.AreEqual(e.durationSeconds, sec.durationSeconds, $"{e.id}.durationSeconds");
            Assert.AreEqual(e.requiredScans, sec.requiredScans, $"{e.id}.requiredScans");
            Assert.AreEqual(e.requiredColonizationProbes, sec.requiredColonizationProbes, $"{e.id}.requiredColonizationProbes");

            BigDouble actualLocal = sec.GetLocalEnergyPerSec();
            Assert.IsTrue(BigDouble.TryParse(e.localEnergyPerSec, out BigDouble expectedLocal));
            Assert.AreEqual(1.0, (actualLocal / expectedLocal).ToDouble(), 1e-4, $"{e.id}.localEnergyPerSec");
            Assert.Greater(actualLocal, new BigDouble(0), $"{e.id}.GetLocalEnergyPerSec() deve essere > 0");
        }
    }

    [Test]
    public void Test04_FullCampaignSimulationPacingAndProportionality()
    {
        var avg6 = GameSimulationTool.RunCampaignSimulation(GameSimulationTool.CampaignPlayerProfile.AveragePlayer, 6.0f);
        Assert.IsTrue(avg6.allPlanetsCompleted, "La simulazione AveragePlayer @ 6h deve completare tutti i 6 pianeti.\n" + avg6.reportText);
        Assert.IsTrue(avg6.isCurveStrictlyMonotonic, "La curva di costo deve essere strettamente monotona.");
        Assert.AreEqual(6, avg6.planets.Count);
        Assert.That(avg6.totalHours, Is.InRange(5.5, 8.2),
            $"Durata AveragePlayer @ 6h fuori finestra [5.5h, 8.2h]: {avg6.totalHours:F2}h\n" + avg6.reportText);
        Assert.AreEqual(14, avg6.planets[5].maxTierReached, "P6 deve attraversare il Tier 14.");

        int planetsWithBottleneckTension = avg6.planets.Count(p => p.peakSaturationPercent >= 50.0);
        Assert.GreaterOrEqual(planetsWithBottleneckTension, 3,
            "Almeno 3 pianeti su 6 devono entrare nella fascia di carico logistico significativo (>=50%) mantenendo margine offline.\n" + avg6.reportText);

        var opt6 = GameSimulationTool.RunCampaignSimulation(GameSimulationTool.CampaignPlayerProfile.OptimisticStation, 6.0f);
        Assert.IsTrue(opt6.allPlanetsCompleted, "La simulazione OptimisticStation @ 6h deve completare tutti i 6 pianeti.\n" + opt6.reportText);
        Assert.Less(opt6.totalMinutes, avg6.totalMinutes, "OptimisticStation deve completare la campagna più velocemente di AveragePlayer.");

        var zero6 = GameSimulationTool.RunCampaignSimulation(GameSimulationTool.CampaignPlayerProfile.PureZeroBonus, 6.0f);
        Assert.IsFalse(zero6.allPlanetsCompleted, "PureZeroBonus (senza Stazione e Teorie) deve fermarsi naturalmente al muro prima di completare P6.\n" + zero6.reportText);
        Assert.IsFalse(zero6.planets[5].completed, "P6 non deve risultare completabile con le sole ricerche (PureZeroBonus).\n" + zero6.reportText);

        // Verifica proporzionalità di mainLoopTimeExpectedHours (3h dimezza, 12h raddoppia)
        var avg3 = GameSimulationTool.RunCampaignSimulation(GameSimulationTool.CampaignPlayerProfile.AveragePlayer, 3.0f);
        var avg12 = GameSimulationTool.RunCampaignSimulation(GameSimulationTool.CampaignPlayerProfile.AveragePlayer, 12.0f);
        Assert.IsTrue(avg3.allPlanetsCompleted && avg12.allPlanetsCompleted);

        double ratio3 = avg3.totalMinutes / avg6.totalMinutes;
        double ratio12 = avg12.totalMinutes / avg6.totalMinutes;
        Assert.That(ratio3, Is.InRange(0.45, 0.55), $"3.0h deve dimezzare la durata ({ratio3:F3}x).");
        Assert.That(ratio12, Is.InRange(1.90, 2.10), $"12.0h deve raddoppiare la durata ({ratio12:F3}x).");
    }

    [Test]
    public void Test05_RuntimePacingInvariantsAndOptionA()
    {
        GameManager prevGm = GameManager.Instance;
        PlanetManager prevPm = PlanetManager.Instance;
        ResearchManager prevRm = ResearchManager.Instance;
        DroneManager prevDm = DroneManager.Instance;

        GameObject goGm = new GameObject("Test_GM");
        GameObject goPm = new GameObject("Test_PM");
        GameObject goRm = new GameObject("Test_RM");
        GameObject goDm = new GameObject("Test_DM");

        try
        {
            var gm = goGm.AddComponent<GameManager>();
            var pm = goPm.AddComponent<PlanetManager>();
            var rm = goRm.AddComponent<ResearchManager>();
            var dm = goDm.AddComponent<DroneManager>();

            SetStaticInstance(typeof(GameManager), gm);
            SetStaticInstance(typeof(PlanetManager), pm);
            SetStaticInstance(typeof(ResearchManager), rm);
            SetStaticInstance(typeof(DroneManager), dm);

            PlanetData[] planets = Resources.LoadAll<PlanetData>("Planets")
                .Where(p => p != null)
                .OrderBy(p => p.requiredPlanetValue)
                .ToArray();
            Assert.GreaterOrEqual(planets.Length, 6);
            pm.planets = new List<PlanetData>(planets);
            pm.currentPlanetIndex = 5; // Planet_6 (con maxPlanetaryCapacity < 12376 -> verifica Opzione A!)

            gm.initialLogisticsCap = new BigDouble(4, 0);
            gm.BaseAutoGrowthSpeed = 0.5;
            gm.EmitterCapResearchBonus = 12375; // EmitterCap atteso = 1 + 12375 = 12376, indipendente da maxPlanetaryCapacity
            gm.ResearchMultiplier = new BigDouble(1, 18);
            gm.LogisticsMultiplier = new BigDouble(2, 16);
            gm.OverrideEmitterCount(2500);
            gm.mainLoopTimeExpectedHours = 6.0f;
            gm.RecalculateCaps();

            // 1. Verifica Opzione A: EmitterCap NON clampato da PlanetData.maxPlanetaryCapacity
            Assert.AreEqual(12376, gm.EmitterCap, "Opzione A: EmitterCap deve essere determinato solo da 1 + EmitterCapResearchBonus.");

            // 2. Verifica GetInitialEmitterCountForPlanet
            Assert.AreEqual(0, GameManager.GetInitialEmitterCountForPlanet(0), "Planet 1 parte da 0 emitter.");
            Assert.AreEqual(1, GameManager.GetInitialEmitterCountForPlanet(1), "Planet >= 2 parte da 1 emitter.");

            // 3. Verifica invarianza di CalculatePlanetValue e del rapporto Raw/Logistics across 3h, 6h, 12h
            BigDouble raw6 = gm.RawPassiveProduction;
            BigDouble log6 = gm.LogisticsCap;
            BigDouble pv6 = pm.CalculatePlanetValue();
            double sat6 = (raw6 / log6).ToDouble();
            double growth6 = gm.EmitterAutoGrowthSpeed;
            float probeDur6 = gm.GetEffectiveProbeDurationMultiplier();

            gm.mainLoopTimeExpectedHours = 3.0f;
            BigDouble raw3 = gm.RawPassiveProduction;
            BigDouble log3 = gm.LogisticsCap;
            BigDouble pv3 = pm.CalculatePlanetValue();
            double sat3 = (raw3 / log3).ToDouble();
            double growth3 = gm.EmitterAutoGrowthSpeed;
            float probeDur3 = gm.GetEffectiveProbeDurationMultiplier();

            gm.mainLoopTimeExpectedHours = 12.0f;
            BigDouble raw12 = gm.RawPassiveProduction;
            BigDouble log12 = gm.LogisticsCap;
            BigDouble pv12 = pm.CalculatePlanetValue();
            double sat12 = (raw12 / log12).ToDouble();
            double growth12 = gm.EmitterAutoGrowthSpeed;
            float probeDur12 = gm.GetEffectiveProbeDurationMultiplier();

            // PlanetValue e rapporto saturazione invarianti
            Assert.AreEqual(pv6.ToDouble(), pv3.ToDouble(), pv6.ToDouble() * 1e-6, "CalculatePlanetValue deve restare invariante a 3h.");
            Assert.AreEqual(pv6.ToDouble(), pv12.ToDouble(), pv6.ToDouble() * 1e-6, "CalculatePlanetValue deve restare invariante a 12h.");
            Assert.AreEqual(sat6, sat3, 1e-6, "Rapporto Raw/Log deve restare invariante a 3h.");
            Assert.AreEqual(sat6, sat12, 1e-6, "Rapporto Raw/Log deve restare invariante a 12h.");

            // Velocità scalano linearmente (2x a 3h, 0.5x a 12h); durate sonde scalano inversamente (0.5x a 3h, 2x a 12h)
            Assert.AreEqual(2.0, (raw3 / raw6).ToDouble(), 1e-5, "RawPassiveProduction @ 3h deve essere 2x @ 6h");
            Assert.AreEqual(0.5, (raw12 / raw6).ToDouble(), 1e-5, "RawPassiveProduction @ 12h deve essere 0.5x @ 6h");
            Assert.AreEqual(2.0, (log3 / log6).ToDouble(), 1e-5, "LogisticsCap @ 3h deve essere 2x @ 6h");
            Assert.AreEqual(0.5, (log12 / log6).ToDouble(), 1e-5, "LogisticsCap @ 12h deve essere 0.5x @ 6h");
            Assert.AreEqual(growth6 * 2.0, growth3, 1e-5, "EmitterAutoGrowthSpeed @ 3h deve essere 2x");
            Assert.AreEqual(growth6 * 0.5, growth12, 1e-5, "EmitterAutoGrowthSpeed @ 12h deve essere 0.5x");
            Assert.AreEqual(probeDur6 * 0.5f, probeDur3, 1e-5f, "ProbeDurationMultiplier @ 3h deve essere 0.5x");
            Assert.AreEqual(probeDur6 * 2.0f, probeDur12, 1e-5f, "ProbeDurationMultiplier @ 12h deve essere 2.0x");
        }
        finally
        {
            SetStaticInstance(typeof(GameManager), prevGm);
            SetStaticInstance(typeof(PlanetManager), prevPm);
            SetStaticInstance(typeof(ResearchManager), prevRm);
            SetStaticInstance(typeof(DroneManager), prevDm);

            UnityEngine.Object.DestroyImmediate(goGm);
            UnityEngine.Object.DestroyImmediate(goPm);
            UnityEngine.Object.DestroyImmediate(goRm);
            UnityEngine.Object.DestroyImmediate(goDm);
        }
    }

    [Test]
    public void Test06_CoolingCapacityColonyScalingAndSectorFallbacks()
    {
        // 1. Allineamento 1:1 tra MasterBalanceApplierTool presets e ResearchData su disco
        var resPresets = MasterBalanceApplierTool.GetResearchPresets();
        Assert.AreEqual(52, resPresets.Length);
        ResearchDefinition[] loadedRes = Resources.LoadAll<ResearchDefinition>("ResearchData");
        foreach (var p in resPresets)
        {
            var def = loadedRes.FirstOrDefault(r => r != null && r.id == p.id);
            Assert.IsNotNull(def, $"Preset '{p.id}' mancante in Resources/ResearchData.");
            Assert.AreEqual(p.tier, def.tier, $"{p.id}.tier");
            Assert.AreEqual(p.target, def.target, $"{p.id}.target");
            Assert.AreEqual(p.type, def.type, $"{p.id}.type");
            Assert.AreEqual(p.maxLevel, def.maxLevel, $"{p.id}.maxLevel");
            Assert.AreEqual(p.costFactor, def.costFactor, 0.001f, $"{p.id}.costFactor");
            Assert.AreEqual(p.bonusValue, def.bonusValue, Math.Max(1e-6, Math.Abs(p.bonusValue) * 1e-4), $"{p.id}.bonusValue");
            BigDouble expectedCost = p.GetBaseCost();
            Assert.AreEqual(1.0, (def.baseCost / expectedCost).ToDouble(), 1e-4, $"{p.id}.baseCost");
        }

        // 2. Verifica SectorTargetSO.GetLocalEnergyPerSec() fallback + SectorDetailPopup Wormhole/Pacing duration helper
        SectorTargetSO testSector = ScriptableObject.CreateInstance<SectorTargetSO>();
        GameManager prevGm = GameManager.Instance;
        ResearchManager prevRm = ResearchManager.Instance;
        DroneManager prevDm = DroneManager.Instance;

        GameObject goGm = new GameObject("Test06_GM");
        GameObject goRm = new GameObject("Test06_RM");
        GameObject goDm = new GameObject("Test06_DM");

        try
        {
            testSector.id = "Test_Colony_Sector";
            testSector.tierDistanceLevel = 2;
            testSector.fixedEnergyCost = "1e6";
            testSector.localEnergyPerSec = "";
            testSector.colonyShipmentIntervalMinutes = 10f;
            testSector.colonyShipmentIridiumAmount = 10;

            Assert.AreEqual(1e4, testSector.GetLocalEnergyPerSec().ToDouble(), 1e-2, "Fallback Empty localEnergyPerSec = fixedEnergyCost * 0.01");
            testSector.localEnergyPerSec = "0";
            Assert.AreEqual(1e4, testSector.GetLocalEnergyPerSec().ToDouble(), 1e-2, "Fallback '0' localEnergyPerSec = fixedEnergyCost * 0.01");
            testSector.fixedEnergyCost = "100";
            Assert.AreEqual(20.0, testSector.GetLocalEnergyPerSec().ToDouble(), 1e-5, "Fallback minFloor = 10 * tierDistanceLevel");

            Assert.AreEqual(18f, SectorDetailPopup.ComputeEffectiveFlightDurationSeconds(200f, 0.8f, 0.9f, 0.25f, 0.5f), 0.001f,
                "ComputeEffectiveFlightDurationSeconds deve combinare meteo, stazione, wormhole (-75%) e pacing.");
            Assert.AreEqual(1f, SectorDetailPopup.ComputeEffectiveFlightDurationSeconds(10f, 0.5f, 0.5f, 0.25f, 0.5f), 0.001f,
                "ComputeEffectiveFlightDurationSeconds deve rispettare il clamp minimo di 1s.");

            var gm = goGm.AddComponent<GameManager>();
            var rm = goRm.AddComponent<ResearchManager>();
            var dm = goDm.AddComponent<DroneManager>();

            SetStaticInstance(typeof(GameManager), gm);
            SetStaticInstance(typeof(ResearchManager), rm);
            SetStaticInstance(typeof(DroneManager), dm);

            // 3. Verifica CoolingCapacity in ResearchManager.RecalculateAllResearches() senza azzerare StationCoolingBonus
            var coolDef = loadedRes.FirstOrDefault(r => r != null && r.id == "03b_res_t1_cool");
            Assert.IsNotNull(coolDef);
            var coolItem = new ResearchItem(coolDef) { currentLevel = 5 };
            rm.allResearches = new List<ResearchItem> { coolItem };
            gm.StationCoolingBonus = 25.0f;
            rm.RecalculateAllResearches();
            Assert.AreEqual((float)(coolDef.bonusValue * 5), gm.CoolingResearchBonus, 0.001f,
                "CoolingCapacity deve aggiornare CoolingResearchBonus.");
            Assert.AreEqual(25.0f, gm.StationCoolingBonus, 0.001f,
                "RecalculateAllResearches non deve azzerare StationCoolingBonus.");

            // 4. Verifica scaling passivo Iridio colonie e timer a 3h / 6h / 12h
            dm.allSectors = new List<SectorTargetSO> { testSector };
            dm.sectorDatabase = new Dictionary<string, SectorProgressSaveData>
            {
                {
                    "Test_Colony_Sector",
                    new SectorProgressSaveData
                    {
                        sectorId = "Test_Colony_Sector",
                        isColonized = true,
                        colonyShipmentTimer = 150f
                    }
                }
            };

            gm.mainLoopTimeExpectedHours = 6.0f;
            int iri6 = dm.GetTotalPassiveIridiumPerHour();
            float rem6 = dm.GetRemainingTimeUntilColonyShipment("Test_Colony_Sector");
            float next6 = dm.GetNextColonyShipmentRemainingTime();
            Assert.AreEqual(60, iri6);
            Assert.AreEqual(450f, rem6, 0.01f);
            Assert.AreEqual(450f, next6, 0.01f);

            gm.mainLoopTimeExpectedHours = 3.0f;
            Assert.AreEqual(120, dm.GetTotalPassiveIridiumPerHour(), "Passive Iridium/h @ 3h deve essere 2x");
            Assert.AreEqual(225f, dm.GetRemainingTimeUntilColonyShipment("Test_Colony_Sector"), 0.01f, "Timer colonia @ 3h deve essere 0.5x");
            Assert.AreEqual(225f, dm.GetNextColonyShipmentRemainingTime(), 0.01f, "Next timer colonia @ 3h deve essere 0.5x");

            gm.mainLoopTimeExpectedHours = 12.0f;
            Assert.AreEqual(30, dm.GetTotalPassiveIridiumPerHour(), "Passive Iridium/h @ 12h deve essere 0.5x");
            Assert.AreEqual(900f, dm.GetRemainingTimeUntilColonyShipment("Test_Colony_Sector"), 0.01f, "Timer colonia @ 12h deve essere 2x");
            Assert.AreEqual(900f, dm.GetNextColonyShipmentRemainingTime(), 0.01f, "Next timer colonia @ 12h deve essere 2x");

            // ProcessOfflineColonies riceve secondi gia' scalati per tempoScale; disabilita GameManager.Instance per evitare SaveGame su disco in EditMode
            double pacedOffline3h = 600.0 * 2.0; // 600s reali a 3h = 1200s pacing (150 + 1200 = 1350s -> 2 consegne da 10 Iridio, residuo 150s)
            SetStaticInstance(typeof(GameManager), null);
            int offlineGained = dm.ProcessOfflineColonies(pacedOffline3h);
            Assert.AreEqual(20, offlineGained, "ProcessOfflineColonies con 1200s paced + 150s timer deve produrre 2 spedizioni (20 Iridio).");
            Assert.AreEqual(150f, dm.sectorDatabase["Test_Colony_Sector"].colonyShipmentTimer, 0.01f);
        }
        finally
        {
            SetStaticInstance(typeof(GameManager), prevGm);
            SetStaticInstance(typeof(ResearchManager), prevRm);
            SetStaticInstance(typeof(DroneManager), prevDm);

            UnityEngine.Object.DestroyImmediate(testSector);
            UnityEngine.Object.DestroyImmediate(goGm);
            UnityEngine.Object.DestroyImmediate(goRm);
            UnityEngine.Object.DestroyImmediate(goDm);
        }
    }

    [Test]
    public void Test07_OrbitalStationSaveSurvivesApplicationQuitOrder()
    {
        OrbitalStationManager prevStation = OrbitalStationManager.ActiveInstance;
        FieldInfo quittingField = typeof(OrbitalStationManager).GetField("_isApplicationQuitting", BindingFlags.NonPublic | BindingFlags.Static);
        bool prevQuitting = quittingField != null && (bool)quittingField.GetValue(null);

        GameObject goStation = new GameObject("Test07_OrbitalStation");
        try
        {
            var osm = goStation.AddComponent<OrbitalStationManager>();
            SetStaticInstance(typeof(OrbitalStationManager), osm);
            if (quittingField != null) quittingField.SetValue(null, false);
            osm.InitializeDatabase();

            osm.GetPiece("orbital_ring").currentLevel = 3;
            osm.GetPiece("probe_dock").currentLevel = 2;
            osm.GetPiece("mod_vault").currentLevel = 1;
            osm.GetPiece("mod_condenser").currentLevel = 1;
            osm.activeJobs.Add(new StationConstructionJob
            {
                pieceId = "orbital_ring",
                targetLevel = 4,
                startTimestampUTC = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                durationSeconds = 10f
            });

            // Simula OnApplicationQuit su OrbitalStationManager PRIMA di GameManager.OnApplicationQuit() -> SaveGame()
            MethodInfo onQuitMethod = typeof(OrbitalStationManager).GetMethod("OnApplicationQuit", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(onQuitMethod);
            onQuitMethod.Invoke(osm, null);

            Assert.IsNotNull(OrbitalStationManager.Instance, "Instance non deve diventare null durante quit finché l'oggetto è vivo.");
            Assert.IsNotNull(OrbitalStationManager.ActiveInstance, "ActiveInstance non deve diventare null durante quit finché l'oggetto è vivo.");

            SaveData saved = new SaveData();
            OrbitalStationManager.ActiveInstance.SaveData(saved);

            Assert.AreEqual(2, saved.orbitalStationVisualStage, "orbital_ring lvl 3 deve salvare stage index 2.");
            CollectionAssert.Contains(saved.purchasedStationPieces, "orbital_ring:3");
            CollectionAssert.Contains(saved.purchasedStationPieces, "probe_dock:2");
            CollectionAssert.Contains(saved.purchasedStationPieces, "mod_vault:1");
            CollectionAssert.Contains(saved.purchasedStationPieces, "mod_condenser:1");
            Assert.AreEqual(1, saved.activeStationConstructions.Count, "Cantiere attivo deve restare serializzato.");

            // Verifica round-trip LoadData su una nuova istanza pulita
            if (quittingField != null) quittingField.SetValue(null, false);
            GameObject goRestore = new GameObject("Test07_OrbitalStation_Restore");
            try
            {
                var osmRestore = goRestore.AddComponent<OrbitalStationManager>();
                SetStaticInstance(typeof(OrbitalStationManager), osmRestore);
                osmRestore.LoadData(saved);

                Assert.AreEqual(3, osmRestore.GetPieceLevel("orbital_ring"));
                Assert.AreEqual(2, osmRestore.GetPieceLevel("probe_dock"));
                Assert.AreEqual(1, osmRestore.GetPieceLevel("mod_vault"));
                Assert.AreEqual(1, osmRestore.GetPieceLevel("mod_condenser"));
                Assert.AreEqual(1, osmRestore.activeJobs.Count);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goRestore);
            }
        }
        finally
        {
            if (quittingField != null) quittingField.SetValue(null, prevQuitting);
            SetStaticInstance(typeof(OrbitalStationManager), prevStation);
            UnityEngine.Object.DestroyImmediate(goStation);
        }
    }

    [Test]
    public void Test08_StationFaseBCurrenciesMultipliersAndLogisticsCoupling()
    {
        OrbitalStationManager prevOsm = OrbitalStationManager.ActiveInstance;
        OrbitalMegastructureManager prevMega = OrbitalMegastructureManager.Instance;
        OrbitalDockManager prevDock = OrbitalDockManager.Instance;
        StationBonuses prevSb = StationBonuses.Instance;
        GameManager prevGm = GameManager.Instance;
        PlanetManager prevPm = PlanetManager.Instance;

        GameObject goOsm = new GameObject("Test08_OSM");
        GameObject goSb = new GameObject("Test08_SB");
        GameObject goGm = new GameObject("Test08_GM");

        try
        {
            // Isola da eventuali manager di scena
            SetStaticInstance(typeof(OrbitalMegastructureManager), null);
            SetStaticInstance(typeof(OrbitalDockManager), null);

            var osm = goOsm.AddComponent<OrbitalStationManager>();
            var sb = goSb.AddComponent<StationBonuses>();
            var gm = goGm.AddComponent<GameManager>();

            SetStaticInstance(typeof(OrbitalStationManager), osm);
            SetStaticInstance(typeof(StationBonuses), sb);
            SetStaticInstance(typeof(GameManager), gm);

            osm.InitializeDatabase();

            // 1. Regola Valute & Costi Normalizzati + Monotonia Stretta Stadi 2..40
            var ring = osm.GetPiece("orbital_ring");
            Assert.IsNotNull(ring);
            Assert.AreEqual(40, ring.maxLevel);
            Assert.AreEqual(40, ring.stageConfigs.Count);
            Assert.AreEqual(StationPieceCurrency.Energy, ring.stageConfigs[0].currency, "Anello stadio 1 deve costare Energia.");
            Assert.GreaterOrEqual(ring.stageConfigs[0].cost.ToDouble(), 500.0);
            double prevRingIridiumCost = 0.0;
            for (int i = 1; i < ring.stageConfigs.Count; i++)
            {
                Assert.AreEqual(StationPieceCurrency.PureIridium, ring.stageConfigs[i].currency, $"Anello stadio {i + 1} deve costare PureIridium.");
                double curCost = ring.stageConfigs[i].cost.ToDouble();
                Assert.Greater(curCost, prevRingIridiumCost, $"Anello stadio {i + 1} ({curCost}) deve crescere strettamente rispetto allo stadio {i} ({prevRingIridiumCost}).");
                prevRingIridiumCost = curCost;
            }

            // 1b. Coerenza tra AAA_Orbital_Structures.prefab (stadi 1..8) e OrbitalMegastructureManager
            GameObject ringPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs_UI/Space_Structures_Prefabs/AAA_Orbital_Structures.prefab");
            Assert.IsNotNull(ringPrefab, "AAA_Orbital_Structures.prefab non trovato.");
            var prefabMega = ringPrefab.GetComponent<OrbitalMegastructureManager>();
            Assert.IsNotNull(prefabMega, "OrbitalMegastructureManager mancante su AAA_Orbital_Structures.prefab.");
            Assert.GreaterOrEqual(prefabMega.constructionStages.Count, 8);
            for (int i = 0; i < 8; i++)
            {
                var st = prefabMega.constructionStages[i];
                Assert.AreEqual(OrbitalMegastructureManager.GetDefaultStageCurrency(i), st.currency, $"Prefab stage {i + 1} currency mismatch.");
                Assert.IsTrue(OrbitalMegastructureManager.TryGetBalancedRingStageCost(i, out BigDouble expectedCost));
                Assert.AreEqual(expectedCost.ToDouble(), st.GetParsedCost(i).ToDouble(), 1e-4, $"Prefab stage {i + 1} cost mismatch.");
            }

            var dock = osm.GetPiece("probe_dock");
            Assert.IsNotNull(dock);
            Assert.AreEqual(3, dock.maxLevel);
            Assert.AreEqual(StationPieceCurrency.Energy, dock.stageConfigs[0].currency);
            Assert.AreEqual(StationPieceCurrency.PureIridium, dock.stageConfigs[1].currency);
            Assert.AreEqual(StationPieceCurrency.PureIridium, dock.stageConfigs[2].currency);

            var vault = osm.GetPiece("mod_vault");
            Assert.IsNotNull(vault);
            Assert.AreEqual(5, vault.maxLevel);
            Assert.AreEqual(StationPieceCurrency.Energy, vault.stageConfigs[0].currency);
            Assert.GreaterOrEqual(vault.stageConfigs[0].cost.ToDouble(), 100.0, "Vault Lv.1 non deve essere quasi gratis.");
            for (int i = 1; i < vault.stageConfigs.Count; i++)
                Assert.AreEqual(StationPieceCurrency.PureIridium, vault.stageConfigs[i].currency);

            var condenser = osm.GetPiece("mod_condenser");
            Assert.IsNotNull(condenser);
            Assert.AreEqual(5, condenser.maxLevel);
            Assert.AreEqual(StationPieceCurrency.Energy, condenser.stageConfigs[0].currency);
            Assert.GreaterOrEqual(condenser.stageConfigs[0].cost.ToDouble(), 100.0, "Condenser Lv.1 non deve essere 0.10 Energia.");
            for (int i = 1; i < condenser.stageConfigs.Count; i++)
                Assert.AreEqual(StationPieceCurrency.PureIridium, condenser.stageConfigs[i].currency);

            var astrolabe = osm.GetPiece("mod_astrolabe");
            Assert.IsNotNull(astrolabe);
            Assert.AreEqual(5, astrolabe.maxLevel);
            Assert.AreEqual(StationPieceCurrency.Energy, astrolabe.stageConfigs[0].currency);
            for (int i = 1; i < astrolabe.stageConfigs.Count; i++)
                Assert.AreEqual(StationPieceCurrency.PureIridium, astrolabe.stageConfigs[i].currency);

            // 2. Curva Moltiplicatore Anello (40 stadi calibrati su P1..P6 6-8h: Mk I..V crescenti fino a ~3.70e11 a stadio 40 = 30% della progressione P6)
            double mult8 = StationBonuses.CalculateOrbitalRingMultiplierForStages(8);
            double mult16 = StationBonuses.CalculateOrbitalRingMultiplierForStages(16);
            double mult24 = StationBonuses.CalculateOrbitalRingMultiplierForStages(24);
            double mult32 = StationBonuses.CalculateOrbitalRingMultiplierForStages(32);
            double mult40 = StationBonuses.CalculateOrbitalRingMultiplierForStages(40);
            Assert.Greater(mult8, 8.0);
            Assert.Greater(mult16, mult8);
            Assert.Greater(mult24, mult16);
            Assert.Greater(mult32, mult24);
            Assert.GreaterOrEqual(mult40, 2e11, "Anello completo (40/40 a P6) deve contribuire ~3.68e11 (~11.57 log10 = 30%).");
            Assert.LessOrEqual(mult40, 6e11, "Anello completo (40/40 a P6) non deve esplodere oltre 6e11.");

            // 3. Accoppiamento Produzione & Logistica sull'Anello Orbitale + Supporto Termico Condensatore
            ring.currentLevel = 8; // Fine Tier 1
            sb.SetCondenserLevel(3);
            gm.RecalculateCaps();

            double prodMult = sb.GetEnergyProductionMultiplier();
            double logMult = sb.GetLogisticsMultiplier();
            Assert.AreEqual(prodMult, logMult, 1e-6, "Anello Orbitale deve scalare Produzione e Logistica insieme.");
            Assert.Greater(sb.GetCondenserCoolingBonus(), 0f, "Super Condensatore deve fornire supporto termico passivo.");

            BigDouble cappedLog = gm.LogisticsCap;
            ring.currentLevel = 0;
            gm.RecalculateCaps();
            BigDouble baseLog = gm.LogisticsCap;
            Assert.AreEqual(logMult, (cappedLog / baseLog).ToDouble(), 1e-4, "GameManager.LogisticsCap deve scalare con StationBonuses.GetLogisticsMultiplier().");
        }
        finally
        {
            SetStaticInstance(typeof(OrbitalStationManager), prevOsm);
            SetStaticInstance(typeof(OrbitalMegastructureManager), prevMega);
            SetStaticInstance(typeof(OrbitalDockManager), prevDock);
            SetStaticInstance(typeof(StationBonuses), prevSb);
            SetStaticInstance(typeof(GameManager), prevGm);
            SetStaticInstance(typeof(PlanetManager), prevPm);

            UnityEngine.Object.DestroyImmediate(goOsm);
            UnityEngine.Object.DestroyImmediate(goSb);
            UnityEngine.Object.DestroyImmediate(goGm);
        }
    }

    [Test]
    public void Test09_TheoriesFaseCSlotsSnapshotCategoriesAndImpact()
    {
        // 1. Verifica 57 teorie allineate a MasterBalanceApplierTool + nuove categorie
        var expectedTheories = MasterBalanceApplierTool.GetTheoryPresets();
        Assert.AreEqual(57, expectedTheories.Length, "Devono esistere 57 preset di teorie fisiche.");

        PhysicalTheorySO[] loadedTheories = Resources.LoadAll<PhysicalTheorySO>("Physical_Theory");
        Assert.IsNotNull(loadedTheories);
        Assert.AreEqual(57, loadedTheories.Length, "Resources/Physical_Theory deve contenere 57 asset.");

        foreach (var preset in expectedTheories)
        {
            var asset = loadedTheories.FirstOrDefault(t => t != null && t.id == preset.id);
            Assert.IsNotNull(asset, $"Teoria mancante: {preset.id}");
            Assert.IsNotNull(asset.icon, $"Icona mancante per teoria {preset.id}");
            Assert.AreEqual(preset.bonusType, asset.bonusType, $"{preset.id}.bonusType");
            Assert.AreEqual(preset.rarity, asset.rarity, $"{preset.id}.rarity");
            Assert.AreEqual(preset.baseBonusValue, asset.baseBonusValue, 1e-6, $"{preset.id}.baseBonusValue");
            Assert.AreEqual(preset.bonusPerLevel, asset.bonusPerLevel, 1e-6, $"{preset.id}.bonusPerLevel");
            AssertNoMojibake(asset.theoryName, $"{preset.id}.theoryName");
            AssertNoMojibake(asset.discoveryLog, $"{preset.id}.discoveryLog");
        }

        // Verifica presenza di tutte le categorie Fase C
        TheoryBonusType[] requiredCategories = new[]
        {
            TheoryBonusType.EmitterGrowthSpeed,
            TheoryBonusType.ProbeDuration,
            TheoryBonusType.ProbeReward,
            TheoryBonusType.TapEfficiency,
            TheoryBonusType.EmitterCap,
            TheoryBonusType.ScientificNodesGain
        };
        foreach (var cat in requiredCategories)
        {
            Assert.AreEqual(4, loadedTheories.Count(t => t.bonusType == cat),
                $"Categoria {cat} deve avere 4 tier (Base, Avanzata, Rivoluzionaria, Unificata).");
        }

        // 2. Test runtime su Slot 3->5, Snapshot Durata Sonde, TapEfficiency, EmitterCap, ScientificNodesGain & Impatto ~1e9..1e10
        GameManager prevGm = GameManager.Instance;
        PlanetManager prevPm = PlanetManager.Instance;
        DroneManager prevDm = DroneManager.Instance;
        OrbitalStationManager prevOsm = OrbitalStationManager.ActiveInstance;
        StationBonuses prevSb = StationBonuses.Instance;

        GameObject goGm = new GameObject("Test09_GM");
        GameObject goPm = new GameObject("Test09_PM");
        GameObject goDm = new GameObject("Test09_DM");
        GameObject goOsm = new GameObject("Test09_OSM");
        GameObject goSb = new GameObject("Test09_SB");

        try
        {
            var gm = goGm.AddComponent<GameManager>();
            var pm = goPm.AddComponent<PlanetManager>();
            var dm = goDm.AddComponent<DroneManager>();
            var osm = goOsm.AddComponent<OrbitalStationManager>();
            var sb = goSb.AddComponent<StationBonuses>();

            SetStaticInstance(typeof(GameManager), gm);
            SetStaticInstance(typeof(PlanetManager), pm);
            SetStaticInstance(typeof(DroneManager), dm);
            SetStaticInstance(typeof(OrbitalStationManager), osm);
            SetStaticInstance(typeof(StationBonuses), sb);

            osm.InitializeDatabase();
            dm.allTheories = new List<PhysicalTheorySO>(loadedTheories);
            foreach (var th in loadedTheories)
            {
                dm.theoryDatabase[th.id] = new DroneManager.RuntimeTheory { level = PhysicalTheorySO.MAX_LEVEL, accumulatedData = 0 };
            }

            PlanetData[] planets = Resources.LoadAll<PlanetData>("Planets")
                .Where(p => p != null)
                .OrderBy(p => p.requiredPlanetValue)
                .ToArray();
            pm.planets = new List<PlanetData>(planets);
            pm.currentPlanetIndex = 0;

            // A) Slot 0 -> 1..5 legati ai livelli di mod_astrolabe (Sfera Dati Fisici)
            dm.RecalculateUnlockedTheorySlotsOnReset();
            Assert.AreEqual(0, dm.GetMaxActiveTheories(), "Senza mod_astrolabe costruita devono essere disponibili 0 slot teorie.");

            var astrolabePiece = osm.GetPiece("mod_astrolabe");
            Assert.IsNotNull(astrolabePiece, "mod_astrolabe deve esistere nel catalogo di OrbitalStationManager.");
            Assert.AreEqual(5, astrolabePiece.maxLevel, "mod_astrolabe deve avere 5 livelli.");

            for (int lvl = 1; lvl <= 5; lvl++)
            {
                astrolabePiece.currentLevel = lvl;
                Assert.AreEqual(lvl, dm.GetMaxActiveTheories(), $"mod_astrolabe Liv. {lvl} deve sbloccare esattamente {lvl} slot teorie.");
            }

            dm.SyncMaxActiveTheories();
            Assert.IsTrue(dm.TryEquipTheory("Theory_Income_04", 0));
            Assert.IsTrue(dm.TryEquipTheory("Theory_Logistic_04", 1));
            Assert.IsTrue(dm.TryEquipTheory("Theory_Emitter_Cap_04", 2));
            Assert.IsTrue(dm.TryEquipTheory("Theory_Spacecraft_Discount_04", 3));
            Assert.IsTrue(dm.TryEquipTheory("Theory_Research_cost_discount_04", 4));
            Assert.AreEqual(5, dm.activeTheoryIDs.Count);

            // Riduzione/reset livello -> taglia activeTheoryIDs agli slot sbloccati (niente bonus fantasma!)
            astrolabePiece.currentLevel = 3;
            dm.RecalculateUnlockedTheorySlotsOnReset();
            Assert.AreEqual(3, dm.GetMaxActiveTheories());
            Assert.AreEqual(3, dm.activeTheoryIDs.Count, "La riduzione degli slot deve tagliare le teorie equipaggiate oltre gli slot sbloccati.");
            dm.activeTheoryIDs.Clear();
            astrolabePiece.currentLevel = 1;
            dm.SyncMaxActiveTheories();

            // B) Snapshot durata sonda al lancio
            SectorTargetSO mockSector = ScriptableObject.CreateInstance<SectorTargetSO>();
            try
            {
                mockSector.id = "Test_Snapshot_Sector";
                mockSector.targetName = "Settore Test";
                mockSector.fixedEnergyCost = "0";
                mockSector.durationSeconds = 1000;

                gm.mainLoopTimeExpectedHours = 6.0f;
                gm.globalProbeDurationMultiplier = 1.0f;
                dm.unlockedSlots = 2;

                Assert.IsTrue(dm.TryEquipTheory("Theory_Probe_Duration_04", 0));
                dm.LaunchDrone(0, mockSector);
                Assert.AreEqual(1, dm.activeDrones.Count);
                double flightWithTheory = (dm.activeDrones[0].returnTime - dm.activeDrones[0].launchTime).TotalSeconds;
                Assert.Less(flightWithTheory, 300.0, "Con Probe_Duration_04 Lv.3 (5x speed) la durata al lancio deve ridursi (~200s).");

                // Cambio teoria in volo: la sonda 0 deve mantenere il tempo originale!
                Assert.IsTrue(dm.UnequipTheory("Theory_Probe_Duration_04"));
                double flightAfterUnequip = (dm.activeDrones[0].returnTime - dm.activeDrones[0].launchTime).TotalSeconds;
                Assert.AreEqual(flightWithTheory, flightAfterUnequip, 1e-4, "Il cambio teoria a sonda in volo non deve alterarne la durata.");

                dm.LaunchDrone(1, mockSector);
                double secondFlightWithoutTheory = (dm.activeDrones[1].returnTime - dm.activeDrones[1].launchTime).TotalSeconds;
                Assert.Greater(secondFlightWithoutTheory, flightWithTheory * 2.0, "Una nuova sonda senza teoria deve tornare alla durata base.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mockSector);
            }

            // C) TapEfficiency & EmitterCap & Impatto combinato ~1e9..1e10 su P6
            dm.activeTheoryIDs.Clear();
            gm.EmitterCapResearchBonus = 12000;
            gm.ResearchMultiplier = new BigDouble(1, 18);
            gm.LogisticsMultiplier = new BigDouble(2, 16);
            gm.OverrideEmitterCount(12001);
            pm.currentPlanetIndex = 5; // P6
            osm.GetPiece("orbital_ring").currentLevel = 24;
            gm.RecalculateCaps();

            float baseTapMult = gm.SafeZoneMaxMultiplier;
            float baseHeatFactor = gm.GetTapHeatReductionFactor();
            Assert.IsTrue(dm.TryEquipTheory("Theory_Tap_Efficiency_04", 0));
            Assert.Greater(gm.SafeZoneMaxMultiplier, baseTapMult * 10f, "TapEfficiency_04 deve potenziare il moltiplicatore del pulsante.");
            Assert.Less(gm.GetTapHeatReductionFactor(), baseHeatFactor * 0.05f, "TapEfficiency_04 deve abbattere il calore del pulsante.");

            dm.activeTheoryIDs.Clear();
            gm.RecalculateCaps();
            BigDouble basePv = pm.CalculatePlanetValue();
            BigDouble baseReq = pm.GetCurrentPlanetData().GetRequiredPlanetValue();
            double baseRatio = (basePv / baseReq).ToDouble();

            // Build 5 slot endgame (Income_04 + Logistic_04 + Emitter_Cap_04 + Spacecraft_Discount_04 + Research_cost_discount_04)
            astrolabePiece.currentLevel = 5;
            dm.SyncMaxActiveTheories();
            Assert.IsTrue(dm.TryEquipTheory("Theory_Income_04", 0));
            Assert.IsTrue(dm.TryEquipTheory("Theory_Logistic_04", 1));
            Assert.IsTrue(dm.TryEquipTheory("Theory_Emitter_Cap_04", 2));
            Assert.IsTrue(dm.TryEquipTheory("Theory_Spacecraft_Discount_04", 3));
            Assert.IsTrue(dm.TryEquipTheory("Theory_Research_cost_discount_04", 4));

            gm.OverrideEmitterCount(gm.EmitterCap);
            BigDouble boostedPv = pm.CalculatePlanetValue();
            BigDouble discountedReq = pm.GetCurrentPlanetData().GetRequiredPlanetValue();
            double boostedRatio = (boostedPv / discountedReq).ToDouble();
            double directImpact = boostedRatio / baseRatio;
            double researchCostFactor = 1.0 + dm.GetTheoryBonus(TheoryBonusType.ResearchCostDiscount);

            Assert.GreaterOrEqual(directImpact, 5e8, "Build 5 slot Unificata deve fornire ~1e9 impatto diretto su PlanetValue/Req.");
            Assert.GreaterOrEqual(researchCostFactor, 500.0, "ResearchCostDiscount_04 Lv.3 deve dare >= 500x sconto ricerche (~1e10 complessivo).");
        }
        finally
        {
            SetStaticInstance(typeof(GameManager), prevGm);
            SetStaticInstance(typeof(PlanetManager), prevPm);
            SetStaticInstance(typeof(DroneManager), prevDm);
            SetStaticInstance(typeof(OrbitalStationManager), prevOsm);
            SetStaticInstance(typeof(StationBonuses), prevSb);

            UnityEngine.Object.DestroyImmediate(goGm);
            UnityEngine.Object.DestroyImmediate(goPm);
            UnityEngine.Object.DestroyImmediate(goDm);
            UnityEngine.Object.DestroyImmediate(goOsm);
            UnityEngine.Object.DestroyImmediate(goSb);
        }
    }

    [Test]
    public void Test10_SectorsFaseCIridiumDataAndCoverage()
    {
        var expectedSectors = MasterBalanceApplierTool.GetSectorPresets();
        Assert.AreEqual(15, expectedSectors.Length);

        var loadedSectors = Resources.LoadAll<SectorTargetSO>("Sectors/Universal")
            .Where(s => s != null)
            .OrderBy(s => s.tierDistanceLevel)
            .ThenBy(s => s.id, StringComparer.Ordinal)
            .ToList();
        Assert.AreEqual(15, loadedSectors.Count);

        int prevMaxIri = 0;
        int prevShipIri = 0;
        var coveredTheoryIds = new HashSet<string>();

        foreach (var sec in loadedSectors)
        {
            Assert.Greater(sec.minIridiumPerScan, 0, $"{sec.id}.minIridiumPerScan");
            Assert.GreaterOrEqual(sec.maxIridiumPerScan, sec.minIridiumPerScan, $"{sec.id}.maxIridiumPerScan");
            Assert.Greater(sec.maxIridiumPerScan, prevMaxIri, $"{sec.id}.maxIridiumPerScan deve crescere monotonicamente.");
            Assert.Greater(sec.colonyShipmentIridiumAmount, prevShipIri, $"{sec.id}.colonyShipmentIridiumAmount deve crescere monotonicamente.");
            Assert.GreaterOrEqual(sec.minDataDrops, 2, $"{sec.id}.minDataDrops");
            Assert.GreaterOrEqual(sec.maxDataDrops, sec.minDataDrops, $"{sec.id}.maxDataDrops");
            Assert.IsNotNull(sec.theoryPool);
            Assert.GreaterOrEqual(sec.theoryPool.Count, 2, $"{sec.id} deve avere almeno 2 teorie nel pool.");

            prevMaxIri = sec.maxIridiumPerScan;
            prevShipIri = sec.colonyShipmentIridiumAmount;

            foreach (var tp in sec.theoryPool)
            {
                Assert.IsNotNull(tp.theory, $"Voce theoryPool nulla in {sec.id}");
                coveredTheoryIds.Add(tp.theory.id);
            }
        }

        var allTheories = Resources.LoadAll<PhysicalTheorySO>("Physical_Theory");
        Assert.AreEqual(57, allTheories.Length);
        foreach (var th in allTheories)
        {
            if (th.bonusType == TheoryBonusType.ScientificNodesGain)
            {
                Assert.IsFalse(coveredTheoryIds.Contains(th.id),
                    $"Teoria post-endgame {th.id} non deve diluire i pool T1..T5 della prima campagna.");
            }
            else
            {
                Assert.IsTrue(coveredTheoryIds.Contains(th.id), $"Teoria {th.id} mancante nei 15 settori universali.");
            }
        }
    }

    [Test]
    public void Test11_PlanetTravelSectorRequirementFaseD()
    {
        GameManager prevGm = GameManager.Instance;
        PlanetManager prevPm = PlanetManager.Instance;
        DroneManager prevDm = DroneManager.Instance;

        GameObject goGm = new GameObject("Test11_GM");
        GameObject goPm = new GameObject("Test11_PM");
        GameObject goDm = new GameObject("Test11_DM");

        try
        {
            var gm = goGm.AddComponent<GameManager>();
            var pm = goPm.AddComponent<PlanetManager>();
            var dm = goDm.AddComponent<DroneManager>();

            SetStaticInstance(typeof(GameManager), gm);
            SetStaticInstance(typeof(PlanetManager), pm);
            SetStaticInstance(typeof(DroneManager), dm);

            var sectors = Resources.LoadAll<SectorTargetSO>("Sectors/Universal")
                .Where(s => s != null)
                .OrderBy(s => s.tierDistanceLevel)
                .ThenBy(s => s.id, StringComparer.Ordinal)
                .ToList();
            Assert.AreEqual(15, sectors.Count);
            dm.allSectors = sectors;
            dm.sectorDatabase = new Dictionary<string, SectorProgressSaveData>();

            var planets = Resources.LoadAll<PlanetData>("Planets")
                .Where(p => p != null)
                .OrderBy(p => p.requiredPlanetValue)
                .ToList();
            Assert.AreEqual(6, planets.Count);
            pm.planets = planets;

            // 1. Mapping P1..P6 -> Tier settore richiesto (0, 0, 3, 4, 5, 5)
            Assert.AreEqual(0, pm.GetRequiredSectorTierForPlanet(0), "P1 onboarding: nessun settore richiesto.");
            Assert.AreEqual(0, pm.GetRequiredSectorTierForPlanet(1), "P2 onboarding: nessun settore richiesto.");
            Assert.AreEqual(3, pm.GetRequiredSectorTierForPlanet(2), "P3 richiede almeno 1 settore Tier 3.");
            Assert.AreEqual(4, pm.GetRequiredSectorTierForPlanet(3), "P4 richiede almeno 1 settore Tier 4.");
            Assert.AreEqual(5, pm.GetRequiredSectorTierForPlanet(4), "P5 richiede almeno 1 settore Tier 5.");
            Assert.AreEqual(5, pm.GetRequiredSectorTierForPlanet(5), "P6 mappa al Tier 5.");

            // Imposta produzione molto alta per soddisfare sempre requiredPlanetValue su tutti i pianeti testati
            gm.initialLogisticsCap = new BigDouble(1, 35);
            gm.LogisticsMultiplier = new BigDouble(1, 0);
            gm.ResearchMultiplier = new BigDouble(1, 35);
            gm.EmitterCapResearchBonus = 1000;
            gm.OverrideEmitterCount(1001);
            gm.RecalculateCaps();

            // P1 e P2: pronti anche con 0 settori esplorati
            pm.currentPlanetIndex = 0;
            Assert.IsTrue(pm.IsPlanetValueRequirementMet());
            Assert.IsTrue(pm.IsSectorRequirementMet());
            Assert.IsTrue(pm.IsPreparationComplete(), "P1 deve completarsi senza requisiti settore.");

            pm.currentPlanetIndex = 1;
            Assert.IsTrue(pm.IsPlanetValueRequirementMet());
            Assert.IsTrue(pm.IsSectorRequirementMet());
            Assert.IsTrue(pm.IsPreparationComplete(), "P2 deve completarsi senza requisiti settore.");

            // P3 (Tier 3), P4 (Tier 4), P5 (Tier 5): bloccati finche' non si esplora 1 settore del tier corrispondente
            var t2Sector = sectors.First(s => s.tierDistanceLevel == 2);
            var t3Sector = sectors.First(s => s.tierDistanceLevel == 3);
            var t4Sector = sectors.First(s => s.tierDistanceLevel == 4);
            var t5Sector = sectors.First(s => s.tierDistanceLevel == 5);

            // Esplorazione di un settore Tier 2 non deve sbloccare P3
            dm.sectorDatabase[t2Sector.id] = new SectorProgressSaveData { sectorId = t2Sector.id, currentScans = t2Sector.requiredScans, isCompleted = true };
            pm.currentPlanetIndex = 2;
            Assert.IsTrue(pm.IsPlanetValueRequirementMet());
            Assert.IsFalse(pm.IsSectorRequirementMet(), "P3 non deve sbloccarsi con soli settori Tier 2.");
            Assert.IsFalse(pm.IsPreparationComplete());

            // Scansione parziale su T3 non basta; completamento T3 sblocca P3
            dm.sectorDatabase[t3Sector.id] = new SectorProgressSaveData { sectorId = t3Sector.id, currentScans = Math.Max(0, t3Sector.requiredScans - 1), isCompleted = false };
            Assert.IsFalse(pm.IsPreparationComplete(), "Scansione parziale T3 non deve sbloccare P3.");
            dm.sectorDatabase[t3Sector.id].currentScans = t3Sector.requiredScans;
            dm.sectorDatabase[t3Sector.id].isCompleted = true;
            Assert.IsTrue(pm.IsSectorRequirementMet());
            Assert.IsTrue(pm.IsPreparationComplete(), "1 settore T3 completato deve sbloccare P3.");

            // P4 richiede Tier 4
            pm.currentPlanetIndex = 3;
            Assert.IsFalse(pm.IsPreparationComplete(), "P4 deve richiedere almeno 1 settore Tier 4.");
            dm.sectorDatabase[t4Sector.id] = new SectorProgressSaveData { sectorId = t4Sector.id, currentScans = t4Sector.requiredScans, isCompleted = true };
            Assert.IsTrue(pm.IsPreparationComplete(), "1 settore T4 completato deve sbloccare P4.");

            // P5 richiede Tier 5
            pm.currentPlanetIndex = 4;
            Assert.IsFalse(pm.IsPreparationComplete(), "P5 deve richiedere almeno 1 settore Tier 5.");
            dm.sectorDatabase[t5Sector.id] = new SectorProgressSaveData { sectorId = t5Sector.id, currentScans = t5Sector.requiredScans, isCompleted = true };
            Assert.IsTrue(pm.IsPreparationComplete(), "1 settore T5 completato deve sbloccare P5.");
        }
        finally
        {
            SetStaticInstance(typeof(GameManager), prevGm);
            SetStaticInstance(typeof(PlanetManager), prevPm);
            SetStaticInstance(typeof(DroneManager), prevDm);

            UnityEngine.Object.DestroyImmediate(goGm);
            UnityEngine.Object.DestroyImmediate(goPm);
            UnityEngine.Object.DestroyImmediate(goDm);
        }
    }

    [Test]
    public void Test12_OnboardingFirst60sEaseOutTier2AndSectorFocus()
    {
        // 1. Verifica ordine crescente stretto dei costi base Tier 1 (Prod -> Cap -> Log -> Click -> Cool)
        var t1 = Resources.LoadAll<ResearchDefinition>("ResearchData")
            .Where(r => r != null && r.tier == 1)
            .ToDictionary(r => r.id, r => r);

        Assert.IsTrue(t1.ContainsKey("01_res_t1_prod"));
        Assert.IsTrue(t1.ContainsKey("02_res_t1_cap"));
        Assert.IsTrue(t1.ContainsKey("03c_res_t1_log"));
        Assert.IsTrue(t1.ContainsKey("03_res_t1_click"));
        Assert.IsTrue(t1.ContainsKey("03b_res_t1_cool"));

        Assert.That(t1["01_res_t1_prod"].baseCost.ToDouble(), Is.InRange(0.025, 0.055), "01_res_t1_prod deve partire in 0.03-0.05 J.");
        Assert.Less(t1["01_res_t1_prod"].baseCost, t1["02_res_t1_cap"].baseCost);
        Assert.Less(t1["02_res_t1_cap"].baseCost, t1["03c_res_t1_log"].baseCost);
        Assert.Less(t1["03c_res_t1_log"].baseCost, t1["03_res_t1_click"].baseCost);
        Assert.Less(t1["03_res_t1_click"].baseCost, t1["03b_res_t1_cool"].baseCost);

        // 2. Verifica soglia sblocco Tier 2 a 42 upgrade e tenuta FTUE a 3.0s
        var tierReqs = ResearchManager.GetDefaultTierRequirements();
        var t2Req = tierReqs.FirstOrDefault(r => r.tierLevel == 2);
        Assert.IsNotNull(t2Req);
        Assert.AreEqual(42, t2Req.requiredTotalUpgrades, "Tier 2 deve sbloccarsi a 42 upgrade totali.");

        FieldInfo holdConst = typeof(TutorialManager).GetField("FTUE_HOLD_REQUIRED_SECONDS", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(holdConst, "Costante FTUE_HOLD_REQUIRED_SECONDS mancante su TutorialManager.");
        Assert.AreEqual(3.0f, (float)holdConst.GetValue(null), 0.001f, "Step 5 FTUE deve richiedere 3.0s continui reali.");

        // 3. Verifica concentrazione drop dati su Sector_U_T1_01 e copertura 15/15 Base su T1_01..T1_03
        var sectors = Resources.LoadAll<SectorTargetSO>("Sectors/Universal")
            .Where(s => s != null)
            .ToDictionary(s => s.id, s => s);

        var t101 = sectors["Sector_U_T1_01"];
        Assert.AreEqual(3, t101.minDataDrops);
        Assert.AreEqual(4, t101.maxDataDrops);
        Assert.AreEqual(3, t101.theoryPool.Count);
        int totalW = t101.theoryPool.Sum(p => p.dropWeight);
        var starterEntry = t101.theoryPool.FirstOrDefault(p => p.theory != null && p.theory.id == "Theory_Emitter_Growth_01");
        Assert.IsNotNull(starterEntry);
        Assert.GreaterOrEqual((float)starterEntry.dropWeight / totalW, 0.65f, "Theory_Emitter_Growth_01 deve avere peso dominante su Sector_U_T1_01.");

        // 4. Verifica curva ease-out dell'Energy Button (nessun burst su tap singolo, salita percettibile a 1.5s e 3.0s)
        GameManager prevGm = GameManager.Instance;
        GameObject goGm = new GameObject("Test12_GM");
        try
        {
            var gm = goGm.AddComponent<GameManager>();
            SetStaticInstance(typeof(GameManager), gm);
            gm.initialLogisticsCap = new BigDouble(7, -2);
            gm.RecalculateCaps();

            // Verifica ingresso collo di bottiglia a 5 emettitori gia' con Prod Lv.1 (1.45x)
            gm.ResearchMultiplier = 1.45;
            gm.OverrideEmitterCount(5);
            Assert.Greater(gm.RawPassiveProduction, gm.LogisticsCap, "5 emettitori con Prod Lv.1 devono superare initialLogisticsCap=0.07 J/s.");

            // Verifica risoluzione del collo di bottiglia con 03c_res_t1_log Lv.1 (+0.50 -> 0.57 J/s)
            gm.LogisticsResearchBonus = t1["03c_res_t1_log"].bonusValue;
            gm.RecalculateCaps();
            Assert.Less(gm.RawPassiveProduction, gm.LogisticsCap, "03c_res_t1_log Lv.1 deve risolvere il collo di bottiglia iniziale a 5 emettitori.");

            // Verifica dinamica SafeZone ease-out tramite passo esplicito deterministico (senza dipendere da Time.deltaTime in EditMode)
            MethodInfo updateBtn = typeof(GameManager).GetMethod(
                "UpdateEnergyButtonState",
                BindingFlags.NonPublic | BindingFlags.Instance,
                null,
                new[] { typeof(float) },
                null);
            Assert.IsNotNull(updateBtn, "Overload UpdateEnergyButtonState(float) mancante su GameManager.");

            gm.OnEnergyButtonPress();
            // Tap singolo brevissimo (0.05s) -> quasi nessun boost (< 1.05x)
            updateBtn.Invoke(gm, new object[] { 0.05f });
            Assert.Less(gm.CurrentEnergyMultiplier, 1.05f, "Tap singolo brevissimo non deve dare burst.");

            // Tenuta cumulativa 1.50s -> salita percettibile (> 1.60x con ease-out vs 1.43x lineare)
            updateBtn.Invoke(gm, new object[] { 1.45f });
            Assert.Greater(gm.CurrentEnergyMultiplier, 1.60f, "A 1.5s la curva ease-out deve mostrare una salita ben percettibile.");
            Assert.AreEqual(0f, gm.CurrentButtonHeatRate, 0.0001f);

            // Tenuta cumulativa 3.00s -> ~2.35x (vs ~1.86x lineare)
            updateBtn.Invoke(gm, new object[] { 1.50f });
            Assert.That(gm.CurrentEnergyMultiplier, Is.InRange(2.25f, 2.45f), "A 3.0s la curva ease-out deve raggiungere ~2.35x.");
            Assert.AreEqual(0f, gm.CurrentButtonHeatRate, 0.0001f);
        }
        finally
        {
            SetStaticInstance(typeof(GameManager), prevGm);
            UnityEngine.Object.DestroyImmediate(goGm);
        }
    }

    [Test]
    public void Test13_ThreePillarProgressionSplit40_30_30()
    {
        var planets = Resources.LoadAll<PlanetData>("Planets")
            .Where(p => p != null)
            .OrderBy(p => p.requiredPlanetValue)
            .ToArray();
        Assert.AreEqual(6, planets.Length);

        double[] expectedProdMults = { 1.0, 4.0, 12.0, 40.0, 150.0, 550.0 };
        for (int i = 0; i < 6; i++)
        {
            Assert.AreEqual(expectedProdMults[i], planets[i].productionMultiplier.ToDouble(), 1e-6, $"P{i + 1} productionMultiplier invariato.");
        }
        Assert.AreEqual(1e3, planets[0].requiredPlanetValue.ToDouble(), 1.0, "P1 (Endiora) target deve restare 1e3.");
        Assert.AreEqual(1e40, planets[5].requiredPlanetValue.ToDouble(), 1e36, "P6 (Vespera-X2C) target deve restare 1e40.");

        var avg6 = GameSimulationTool.RunCampaignSimulation(GameSimulationTool.CampaignPlayerProfile.AveragePlayer, 6.0f);
        Assert.IsTrue(avg6.allPlanetsCompleted, avg6.reportText);
        Assert.AreEqual(6, avg6.planets.Count);

        var p6 = avg6.planets[5];
        Assert.GreaterOrEqual(p6.finalSaturationPercent, 80.0, "P6 deve completarsi in equilibrio dinamico (>=80% saturazione).");
        Assert.GreaterOrEqual(p6.totalPillarLog10 + p6.baseLog10, 40.0 - 0.05, "La somma dei 3 pilastri + base deve raggiungere 1e40 (40 log10).");

        // Coerenza matematica esatta su tutti i 6 pianeti (sia ramo LOG sia ramo RAW):
        // baseLog10 + totalPillarLog10 == log10(PlanetValue * (1 + travelDiscount))
        foreach (var pr in avg6.planets)
        {
            double actualWithDiscountLog10 = BigDouble.Log10(pr.finalPlanetValue / pr.requiredPlanetValue * planets[pr.planetIndex - 1].requiredPlanetValue);
            Assert.AreEqual(actualWithDiscountLog10, pr.totalPillarLog10 + pr.baseLog10, 0.05,
                $"Decomposizione log10 incoerente su P{pr.planetIndex} (AveragePlayer).");
        }

        // Ripartizione target 40% Ricerche / 30% Stazione Spaziale / 30% Artefatti (Teorie Fisiche)
        Assert.That(avg6.p6ResearchSharePercent, Is.InRange(38.0, 42.0),
            $"Peso Ricerche su P6 fuori target 40% +/-2%: {avg6.p6ResearchSharePercent:F2}%\n{avg6.reportText}");
        Assert.That(avg6.p6StationSharePercent, Is.InRange(28.0, 32.0),
            $"Peso Stazione su P6 fuori target 30% +/-2%: {avg6.p6StationSharePercent:F2}%\n{avg6.reportText}");
        Assert.That(avg6.p6TheoriesSharePercent, Is.InRange(28.0, 32.0),
            $"Peso Teorie su P6 fuori target 30% +/-2%: {avg6.p6TheoriesSharePercent:F2}%\n{avg6.reportText}");

        var opt6 = GameSimulationTool.RunCampaignSimulation(GameSimulationTool.CampaignPlayerProfile.OptimisticStation, 6.0f);
        Assert.IsTrue(opt6.allPlanetsCompleted, opt6.reportText);
        foreach (var pr in opt6.planets)
        {
            double actualWithDiscountLog10 = BigDouble.Log10(pr.finalPlanetValue / pr.requiredPlanetValue * planets[pr.planetIndex - 1].requiredPlanetValue);
            Assert.AreEqual(actualWithDiscountLog10, pr.totalPillarLog10 + pr.baseLog10, 0.05,
                $"Decomposizione log10 incoerente su P{pr.planetIndex} (OptimisticStation).");
        }
        Assert.That(opt6.p6ResearchSharePercent, Is.InRange(38.0, 42.0), $"Opt Ricerche su P6: {opt6.p6ResearchSharePercent:F2}%");
        Assert.That(opt6.p6StationSharePercent, Is.InRange(28.0, 32.0), $"Opt Stazione su P6: {opt6.p6StationSharePercent:F2}%");
        Assert.That(opt6.p6TheoriesSharePercent, Is.InRange(28.0, 32.0), $"Opt Teorie su P6: {opt6.p6TheoriesSharePercent:F2}%");
    }

    private static void AssertNoMojibake(string value, string label)
    {
        if (string.IsNullOrEmpty(value)) return;
        Assert.IsFalse(value.Contains("\uFFFD"), $"Carattere sostitutivo Unicode corrotto trovato in {label}: '{value}'");
        Assert.IsFalse(value.Contains("Ã"), $"Possibile doppia codifica UTF-8 (mojibake) trovata in {label}: '{value}'");
    }

    private static void SetStaticInstance(Type managerType, object value)
    {
        PropertyInfo prop = managerType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(prop, $"Proprietà Instance non trovata su {managerType.Name}");
        MethodInfo setter = prop.GetSetMethod(true);
        Assert.IsNotNull(setter, $"Setter non trovato per {managerType.Name}.Instance");
        setter.Invoke(null, new[] { value });
    }
}
