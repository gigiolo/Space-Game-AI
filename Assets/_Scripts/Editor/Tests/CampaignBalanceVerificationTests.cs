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
        Assert.AreEqual(55, loaded.Length, "Il database ResearchData deve contenere esattamente 55 ricerche.");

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
            Assert.AreEqual(4.0, gm.initialLogisticsCap.ToDouble(), 0.001, "initialLogisticsCap deve essere 4 in Core_Systems.prefab");
            Assert.AreEqual(0.5, gm.BaseAutoGrowthSpeed, 0.0001, "BaseAutoGrowthSpeed deve essere 0.5 in Core_Systems.prefab");
            Assert.AreEqual(6.0f, gm.mainLoopTimeExpectedHours, 0.001f, "mainLoopTimeExpectedHours deve essere 6.0f");
            Assert.AreEqual(0.5, gm.offlineProductionRatio, 0.0001, "offlineProductionRatio non deve essere alterato (0.5)");
            Assert.AreEqual(7200.0, gm.baseMaxOfflineSeconds, 0.1, "baseMaxOfflineSeconds non deve essere alterato (7200)");

            ResearchManager rm = prefabRoot.GetComponentInChildren<ResearchManager>(true);
            Assert.IsNotNull(rm, "ResearchManager mancante in Core_Systems.prefab");
            Assert.IsNotNull(rm.researchDatabase);
            Assert.AreEqual(55, rm.researchDatabase.Count, "ResearchManager.researchDatabase su Core_Systems.prefab deve avere 55 voci.");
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

        Assert.AreEqual(55, researches.Count);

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
        Assert.That(avg6.totalHours, Is.InRange(5.0, 6.8),
            $"Durata AveragePlayer @ 6h fuori finestra [5.0h, 6.8h]: {avg6.totalHours:F2}h\n" + avg6.reportText);
        Assert.AreEqual(14, avg6.planets[5].maxTierReached, "P6 deve attraversare il Tier 14.");

        int planetsWithBottleneckTension = avg6.planets.Count(p => p.peakSaturationPercent >= 80.0);
        Assert.GreaterOrEqual(planetsWithBottleneckTension, 5,
            "Almeno 5 pianeti su 6 devono entrare nella finestra di tensione logistica (>=80%).\n" + avg6.reportText);

        var zero6 = GameSimulationTool.RunCampaignSimulation(GameSimulationTool.CampaignPlayerProfile.PureZeroBonus, 6.0f);
        Assert.IsTrue(zero6.allPlanetsCompleted, "La simulazione PureZeroBonus @ 6h deve completare tutti i 6 pianeti.\n" + zero6.reportText);
        Assert.That(zero6.totalHours, Is.InRange(9.0, 11.2),
            $"Durata PureZeroBonus @ 6h fuori finestra [9.0h, 11.2h]: {zero6.totalHours:F2}h\n" + zero6.reportText);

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
        Assert.AreEqual(55, resPresets.Length);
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
