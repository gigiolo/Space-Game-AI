#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BreakInfinity;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Suite di test EditMode per il sistema di Tutorial a 2 fasi:
/// - Ricerca Logistica Tier 1 (03c_res_t1_log)
/// - Gating reale di Vault (mod_vault), Dock Sonde (probe_dock), Anello (orbital_ring) e sblocco gratuito Condensatore Liv. 1
/// - Flusso completo dei 9 obiettivi HUD, completamento retroattivo, ricompense e sblocco progressivo HUD
/// - Persistenza su SaveData, preservazione al Reset Quantistico e azzeramento su Hard Reset.
/// </summary>
[TestFixture]
public class TutorialObjectiveTestSuite
{
    private string _savedUserGameBackupPath;
    private string _savedUserBakBackupPath;
    private string _savedUserTmpBackupPath;

    [SetUp]
    public void Setup()
    {
        BackupUserRealSave();
        SaveManager.DeleteSaveFile();
    }

    [TearDown]
    public void TearDown()
    {
        RestoreUserRealSave();
    }

    private void BackupUserRealSave()
    {
        try
        {
            string main = SaveManager.GetSavePath();
            string bak = SaveManager.GetBackupPath();
            string tmp = SaveManager.GetTempPath();
            string dir = Application.persistentDataPath;

            _savedUserGameBackupPath = Path.Combine(dir, "tutorial_test_save_backup.tmp");
            _savedUserBakBackupPath = Path.Combine(dir, "tutorial_test_bak_backup.tmp");
            _savedUserTmpBackupPath = Path.Combine(dir, "tutorial_test_tmp_backup.tmp");

            if (File.Exists(main)) File.Copy(main, _savedUserGameBackupPath, true);
            if (File.Exists(bak)) File.Copy(bak, _savedUserBakBackupPath, true);
            if (File.Exists(tmp)) File.Copy(tmp, _savedUserTmpBackupPath, true);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[TutorialObjectiveTestSuite] Backup warning: {ex.Message}");
        }
    }

    private void RestoreUserRealSave()
    {
        try
        {
            SaveManager.DeleteSaveFile();
            string main = SaveManager.GetSavePath();
            string bak = SaveManager.GetBackupPath();
            string tmp = SaveManager.GetTempPath();

            if (!string.IsNullOrEmpty(_savedUserGameBackupPath) && File.Exists(_savedUserGameBackupPath))
            {
                File.Copy(_savedUserGameBackupPath, main, true);
                File.Delete(_savedUserGameBackupPath);
            }
            if (!string.IsNullOrEmpty(_savedUserBakBackupPath) && File.Exists(_savedUserBakBackupPath))
            {
                File.Copy(_savedUserBakBackupPath, bak, true);
                File.Delete(_savedUserBakBackupPath);
            }
            if (!string.IsNullOrEmpty(_savedUserTmpBackupPath) && File.Exists(_savedUserTmpBackupPath))
            {
                File.Copy(_savedUserTmpBackupPath, tmp, true);
                File.Delete(_savedUserTmpBackupPath);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[TutorialObjectiveTestSuite] Restore warning: {ex.Message}");
        }
    }

    [Test]
    public void Test01_Tier1LogisticsResearchExistsAndIncreasesCap()
    {
        ResearchDefinition[] loaded = Resources.LoadAll<ResearchDefinition>("ResearchData");
        Assert.IsNotNull(loaded);

        ResearchDefinition logDef = loaded.FirstOrDefault(r => r != null && r.id == "03c_res_t1_log");
        Assert.IsNotNull(logDef, "La ricerca logistica Tier 1 '03c_res_t1_log' deve esistere in Resources/ResearchData.");
        Assert.AreEqual(1, logDef.tier);
        Assert.AreEqual(ResearchType.Additive, logDef.type);
        Assert.AreEqual(ResearchTarget.LogisticsCapacity, logDef.target);
        Assert.AreEqual(0.50, logDef.bonusValue, 0.0001);
        Assert.AreEqual(0.45, logDef.baseCost.ToDouble(), 0.0001);
        Assert.AreEqual(1.29f, logDef.costFactor, 0.001f);
        Assert.AreEqual(15, logDef.maxLevel);
        Assert.IsNotNull(logDef.icon, "Icona mancante per 03c_res_t1_log.");

        var prevGm = GameManager.Instance;
        var prevRm = ResearchManager.Instance;
        var prevPm = PlanetManager.Instance;
        var prevDm = DroneManager.Instance;
        var prevSb = StationBonuses.Instance;

        GameObject goGm = new GameObject("Test_GM");
        GameObject goRm = new GameObject("Test_RM");
        try
        {
            GameManager gm = goGm.AddComponent<GameManager>();
            ResearchManager rm = goRm.AddComponent<ResearchManager>();
            SetStaticInstance(typeof(GameManager), gm);
            SetStaticInstance(typeof(ResearchManager), rm);
            SetStaticInstance(typeof(PlanetManager), null);
            SetStaticInstance(typeof(DroneManager), null);
            SetStaticInstance(typeof(StationBonuses), null);

            gm.initialLogisticsCap = new BigDouble(7, -2);
            gm.RecalculateCaps();
            double baseCap = gm.LogisticsCap.ToDouble();
            Assert.AreEqual(0.07, baseCap, 0.001);

            rm.researchDatabase = new List<ResearchDefinition>(loaded);
            rm.InitializeDatabase();

            ResearchItem logItem = rm.allResearches.FirstOrDefault(r => r != null && r.id == "03c_res_t1_log");
            Assert.IsNotNull(logItem);
            logItem.currentLevel = 1;
            rm.RecalculateAllResearches();

            Assert.AreEqual(0.50, gm.LogisticsResearchBonus.ToDouble(), 0.001);
            Assert.AreEqual(0.57, gm.LogisticsCap.ToDouble(), 0.001, "Livello 1 di 03c_res_t1_log deve portare LogisticsCap da 0.07 a 0.57.");
        }
        finally
        {
            SetStaticInstance(typeof(GameManager), prevGm);
            SetStaticInstance(typeof(ResearchManager), prevRm);
            SetStaticInstance(typeof(PlanetManager), prevPm);
            SetStaticInstance(typeof(DroneManager), prevDm);
            SetStaticInstance(typeof(StationBonuses), prevSb);
            UnityEngine.Object.DestroyImmediate(goGm);
            UnityEngine.Object.DestroyImmediate(goRm);
        }
    }

    [Test]
    public void Test02_StationGating_DockSlotsRingPrereqAndCondenserFreeUnlock()
    {
        var prevGm = GameManager.Instance;
        var prevOsm = OrbitalStationManager.Instance;
        var prevSb = StationBonuses.Instance;
        var prevDm = DroneManager.Instance;
        var prevPm = PlanetManager.Instance;

        GameObject goGm = new GameObject("Test_GM");
        GameObject goOsm = new GameObject("Test_OSM");
        GameObject goSb = new GameObject("Test_SB");
        GameObject goDm = new GameObject("Test_DM");
        GameObject goPm = new GameObject("Test_PM");
        SectorTargetSO mockSector = ScriptableObject.CreateInstance<SectorTargetSO>();

        try
        {
            GameManager gm = goGm.AddComponent<GameManager>();
            OrbitalStationManager osm = goOsm.AddComponent<OrbitalStationManager>();
            StationBonuses sb = goSb.AddComponent<StationBonuses>();
            DroneManager dm = goDm.AddComponent<DroneManager>();
            PlanetManager pm = goPm.AddComponent<PlanetManager>();

            SetStaticInstance(typeof(GameManager), gm);
            SetStaticInstance(typeof(OrbitalStationManager), osm);
            SetStaticInstance(typeof(StationBonuses), sb);
            SetStaticInstance(typeof(DroneManager), dm);
            SetStaticInstance(typeof(PlanetManager), pm);

            osm.InitializeDatabase();

            // 1. Dock Sonde = 0 -> 0 slot e nessun lancio consentito
            Assert.AreEqual(0, sb.GetTotalProbeSlots(), "Con probe_dock a livello 0, GetTotalProbeSlots deve essere 0.");
            sb.ApplyAllBonuses();
            Assert.AreEqual(0, dm.unlockedSlots);
            Assert.IsFalse(dm.HasAvailableSlot());

            mockSector.id = "test_sector";
            mockSector.fixedEnergyCost = "10";
            mockSector.durationSeconds = 30;
            gm.AddEnergy(1000);
            dm.LaunchDrone(0, mockSector);
            Assert.AreEqual(0, dm.activeDrones.Count, "Senza probe_dock Liv. 1 non devono partire sonde.");
            Assert.AreEqual(1000.0, gm.CurrentEnergy.ToDouble(), 0.01, "Non deve spendere energia se non ci sono slot.");

            // Dock Sonde = 1 -> 1 slot; 2 -> 2 slot; 3 -> 3 slot
            osm.GetPiece("probe_dock").currentLevel = 1;
            sb.ApplyAllBonuses();
            Assert.AreEqual(1, sb.GetTotalProbeSlots());
            Assert.IsTrue(dm.HasAvailableSlot());

            osm.GetPiece("probe_dock").currentLevel = 2;
            Assert.AreEqual(2, sb.GetTotalProbeSlots());
            osm.GetPiece("probe_dock").currentLevel = 3;
            Assert.AreEqual(3, sb.GetTotalProbeSlots());

            // 2. Super Condensatore gratuito al Livello 1 per tutorial
            Assert.IsFalse(osm.IsSuperCondenserBuilt());
            bool unlockedCondenser = osm.UnlockCondenserLevel1FreeForTutorial(playRevealAnimation: false);
            Assert.IsTrue(unlockedCondenser);
            Assert.IsTrue(osm.IsSuperCondenserBuilt());
            Assert.AreEqual(1, osm.GetPieceLevel("mod_condenser"));
            Assert.AreEqual(1, sb.CondenserLevel);
            Assert.IsFalse(osm.GetPiece("mod_condenser").IsMaxed(), "Condensatore Liv. 1 deve restare potenziabile ai livelli 2-5.");

            // 3. Prerequisito Anello Orbitale sul Pianeta 1 per il primo viaggio spaziale
            PlanetData[] planets = Resources.LoadAll<PlanetData>("Planets")
                .Where(p => p != null)
                .OrderBy(p => p.requiredPlanetValue)
                .ToArray();
            pm.planets = new List<PlanetData>(planets);
            pm.currentPlanetIndex = 0;

            gm.initialLogisticsCap = new BigDouble(1, 20);
            gm.ResearchMultiplier = new BigDouble(1, 20);
            gm.EmitterCapResearchBonus = 500;
            gm.OverrideEmitterCount(100);
            gm.RecalculateCaps();

            Assert.IsTrue(pm.IsPlanetValueRequirementMet());
            Assert.IsFalse(pm.IsStationLaunchPrerequisiteMet(), "P1 richiede orbital_ring >= 1.");
            Assert.IsFalse(pm.IsPreparationComplete(), "Il varco su P1 deve restare bloccato finché orbital_ring == 0.");

            osm.GetPiece("orbital_ring").currentLevel = 1;
            Assert.IsTrue(pm.IsStationLaunchPrerequisiteMet());
            Assert.IsTrue(pm.IsPreparationComplete(), "Con orbital_ring >= 1 e valore sufficiente, il varco su P1 è pronto.");
        }
        finally
        {
            SetStaticInstance(typeof(GameManager), prevGm);
            SetStaticInstance(typeof(OrbitalStationManager), prevOsm);
            SetStaticInstance(typeof(StationBonuses), prevSb);
            SetStaticInstance(typeof(DroneManager), prevDm);
            SetStaticInstance(typeof(PlanetManager), prevPm);
            UnityEngine.Object.DestroyImmediate(mockSector);
            UnityEngine.Object.DestroyImmediate(goGm);
            UnityEngine.Object.DestroyImmediate(goOsm);
            UnityEngine.Object.DestroyImmediate(goSb);
            UnityEngine.Object.DestroyImmediate(goDm);
            UnityEngine.Object.DestroyImmediate(goPm);
        }
    }

    [Test]
    public void Test03_NineObjectivesFlowRewardsProgressiveHUDAndRetroactiveCompletion()
    {
        var prevGm = GameManager.Instance;
        var prevOsm = OrbitalStationManager.Instance;
        var prevSb = StationBonuses.Instance;
        var prevDm = DroneManager.Instance;
        var prevRm = ResearchManager.Instance;
        var prevPm = PlanetManager.Instance;
        var prevTm = TutorialManager.Instance;

        GameObject goGm = new GameObject("Test_GM");
        GameObject goOsm = new GameObject("Test_OSM");
        GameObject goSb = new GameObject("Test_SB");
        GameObject goDm = new GameObject("Test_DM");
        GameObject goRm = new GameObject("Test_RM");
        GameObject goPm = new GameObject("Test_PM");
        GameObject goTm = new GameObject("Test_TM");

        try
        {
            GameManager gm = goGm.AddComponent<GameManager>();
            OrbitalStationManager osm = goOsm.AddComponent<OrbitalStationManager>();
            StationBonuses sb = goSb.AddComponent<StationBonuses>();
            DroneManager dm = goDm.AddComponent<DroneManager>();
            ResearchManager rm = goRm.AddComponent<ResearchManager>();
            PlanetManager pm = goPm.AddComponent<PlanetManager>();
            TutorialManager tm = goTm.AddComponent<TutorialManager>();

            SetStaticInstance(typeof(GameManager), gm);
            SetStaticInstance(typeof(OrbitalStationManager), osm);
            SetStaticInstance(typeof(StationBonuses), sb);
            SetStaticInstance(typeof(DroneManager), dm);
            SetStaticInstance(typeof(ResearchManager), rm);
            SetStaticInstance(typeof(PlanetManager), pm);
            SetStaticInstance(typeof(TutorialManager), tm);

            gm.LoadGame(); // Inizializza stato pulito e imposta _hasLoadedData/_isGameFullyLoaded
            osm.InitializeDatabase();
            rm.researchDatabase = new List<ResearchDefinition>(Resources.LoadAll<ResearchDefinition>("ResearchData"));
            rm.InitializeDatabase();
            pm.planets = Resources.LoadAll<PlanetData>("Planets").Where(p => p != null).OrderBy(p => p.requiredPlanetValue).ToList();
            pm.currentPlanetIndex = 0;

            tm.EnsureDefaultObjectivesConfigured();
            SetPrivateField(tm, "_currentStep", FTUEStep.Completed);

            Assert.AreEqual(10, tm.objectives.Count, "La scaletta deve avere esattamente 10 obiettivi (inclusa Sfera Dati Fisici, senza Reset Quantistico).");
            Assert.IsFalse(tm.objectives.Any(o => o.id.Contains("quantum", StringComparison.OrdinalIgnoreCase)));
            Assert.IsFalse(tm.IsHangarFeatureUnlocked());
            Assert.IsFalse(tm.IsArtifactsFeatureUnlocked());
            Assert.IsFalse(tm.IsPlanetStatusFeatureUnlocked());

            // 1. obj_emitters_5 -> sblocca cap con 02_res_t1_cap (Lv. 2 -> cap 5) -> avanza senza premi artificiali
            var capRes = rm.allResearches.First(r => r.id == "02_res_t1_cap");
            capRes.currentLevel = 2;
            rm.RecalculateAllResearches();
            gm.OverrideEmitterCount(5);
            tm.EvaluateObjectives();
            Assert.AreEqual("obj_logistics_1", tm.GetCurrentObjectiveSnapshot().currentObjective.id);

            // 2. obj_logistics_1 -> nessuna iniezione energia artificiale
            BigDouble energyBefore2 = gm.CurrentEnergy;
            var logRes = rm.allResearches.First(r => r.id == "03c_res_t1_log");
            logRes.currentLevel = 1;
            rm.RecalculateAllResearches();
            tm.EvaluateObjectives();
            Assert.AreEqual(energyBefore2.ToDouble(), gm.CurrentEnergy.ToDouble(), 0.01);
            Assert.AreEqual("obj_vault_1", tm.GetCurrentObjectiveSnapshot().currentObjective.id);

            // 3 + 4. obj_vault_1 + Completamento Retroattivo in cascata dell'obiettivo 4 (distrugge asteroide in anticipo!) -> nessun Iridio extra
            BigDouble iridiumBefore34 = gm.PureIridium;
            gm.RecordAsteroidDestroyed();
            osm.GetPiece("mod_vault").currentLevel = 1;
            tm.EvaluateObjectives();
            Assert.AreEqual(iridiumBefore34.ToDouble(), gm.PureIridium.ToDouble(), 0.01);
            Assert.AreEqual("obj_dock_1", tm.GetCurrentObjectiveSnapshot().currentObjective.id);

            // 5. obj_dock_1 -> sblocca Hangar button & slot
            osm.GetPiece("probe_dock").currentLevel = 1;
            sb.ApplyAllBonuses();
            Assert.IsTrue(tm.IsHangarFeatureUnlocked(), "Il pulsante Hangar deve sbloccarsi con probe_dock >= 1.");
            tm.EvaluateObjectives();
            Assert.AreEqual("obj_probe_1", tm.GetCurrentObjectiveSnapshot().currentObjective.id);

            // 6. obj_probe_1 -> sblocca Artifacts button
            gm.RecordProbeSent(1);
            tm.EvaluateObjectives();
            Assert.IsTrue(tm.IsArtifactsFeatureUnlocked(), "Il pulsante Teorie/Artefatti deve sbloccarsi dopo la prima sonda.");
            Assert.AreEqual("obj_astrolabe_1", tm.GetCurrentObjectiveSnapshot().currentObjective.id);

            // 7. obj_astrolabe_1 -> costruisce Sfera Dati Fisici Liv. 1 (sblocca 1° slot)
            BigDouble iridiumBefore7 = gm.PureIridium;
            osm.GetPiece("mod_astrolabe").currentLevel = 1;
            dm.SyncMaxActiveTheories();
            tm.EvaluateObjectives();
            Assert.AreEqual(iridiumBefore7.ToDouble(), gm.PureIridium.ToDouble(), 0.01);
            Assert.AreEqual("obj_theory_equip", tm.GetCurrentObjectiveSnapshot().currentObjective.id);

            // 8. obj_theory_equip -> simula dati raccolti da sonda, sviluppa ed equipaggia teoria -> nessun Iridio extra
            if (dm.allTheories == null || dm.allTheories.Count == 0)
            {
                dm.allTheories = new List<PhysicalTheorySO>(Resources.LoadAll<PhysicalTheorySO>("Physical_Theory"));
            }
            var seededDef = dm.allTheories[0];
            if (!dm.theoryDatabase.ContainsKey(seededDef.id))
            {
                dm.theoryDatabase[seededDef.id] = new DroneManager.RuntimeTheory();
            }
            dm.theoryDatabase[seededDef.id].accumulatedData += seededDef.GetDataRequiredForLevel(0);
            gm.AddPureIridium(seededDef.GetIridiumCostForLevel(0) + 10);
            Assert.IsTrue(dm.TryUpgradeTheory(seededDef.id));
            BigDouble iridiumBefore8 = gm.PureIridium;
            Assert.IsTrue(dm.TryEquipTheory(seededDef.id, 0));
            tm.EvaluateObjectives();
            Assert.AreEqual(iridiumBefore8.ToDouble(), gm.PureIridium.ToDouble(), 0.01);
            Assert.AreEqual("obj_ring_1", tm.GetCurrentObjectiveSnapshot().currentObjective.id);

            // 9. obj_ring_1 -> sblocca Pianeta button
            osm.GetPiece("orbital_ring").currentLevel = 1;
            Assert.IsTrue(tm.IsPlanetStatusFeatureUnlocked(), "Il pulsante Pianeta deve sbloccarsi con orbital_ring >= 1.");
            tm.EvaluateObjectives();
            Assert.AreEqual("obj_planet_2", tm.GetCurrentObjectiveSnapshot().currentObjective.id);

            // 10. obj_planet_2 -> chiude la track
            BigDouble iridiumBefore10 = gm.PureIridium;
            pm.currentPlanetIndex = 1;
            tm.EvaluateObjectives();
            Assert.AreEqual(iridiumBefore10.ToDouble(), gm.PureIridium.ToDouble(), 0.01);

            Assert.IsTrue(gm.IsObjectiveTrackCompleted);
            Assert.IsFalse(tm.GetCurrentObjectiveSnapshot().isVisible);
        }
        finally
        {
            SetStaticInstance(typeof(GameManager), prevGm);
            SetStaticInstance(typeof(OrbitalStationManager), prevOsm);
            SetStaticInstance(typeof(StationBonuses), prevSb);
            SetStaticInstance(typeof(DroneManager), prevDm);
            SetStaticInstance(typeof(ResearchManager), prevRm);
            SetStaticInstance(typeof(PlanetManager), prevPm);
            SetStaticInstance(typeof(TutorialManager), prevTm);

            UnityEngine.Object.DestroyImmediate(goGm);
            UnityEngine.Object.DestroyImmediate(goOsm);
            UnityEngine.Object.DestroyImmediate(goSb);
            UnityEngine.Object.DestroyImmediate(goDm);
            UnityEngine.Object.DestroyImmediate(goRm);
            UnityEngine.Object.DestroyImmediate(goPm);
            UnityEngine.Object.DestroyImmediate(goTm);
        }
    }

    [Test]
    public void Test04_PersistenceQuantumResetPreservationAndHardResetClear()
    {
        var prevGm = GameManager.Instance;
        var prevOsm = OrbitalStationManager.Instance;
        var prevSb = StationBonuses.Instance;
        var prevDm = DroneManager.Instance;
        var prevRm = ResearchManager.Instance;
        var prevPm = PlanetManager.Instance;

        GameObject goGm = new GameObject("Test_GM");
        GameObject goGm2 = new GameObject("Test_GM2");
        GameObject goDm = new GameObject("Test_DM");

        try
        {
            GameManager gm = goGm.AddComponent<GameManager>();
            DroneManager dm = goDm.AddComponent<DroneManager>();
            SetStaticInstance(typeof(GameManager), gm);
            SetStaticInstance(typeof(DroneManager), dm);
            SetStaticInstance(typeof(OrbitalStationManager), null);
            SetStaticInstance(typeof(StationBonuses), null);
            SetStaticInstance(typeof(ResearchManager), null);
            SetStaticInstance(typeof(PlanetManager), null);

            gm.LoadGame();
            gm.IsTutorialCompleted = true;
            gm.IsIntroCompleted = true;
            gm.IsFirstSession = false;
            gm.CurrentObjectiveIndex = 4;
            gm.CompletedObjectiveIds.Add("obj_emitters_5");
            gm.ClaimedObjectiveIds.Add("obj_emitters_5");
            gm.ClaimedObjectiveIds.Add("obj_logistics_1");
            gm.SaveGame();

            // Ricaricamento su nuova istanza GameManager
            GameManager gmReload = goGm2.AddComponent<GameManager>();
            SetStaticInstance(typeof(GameManager), gmReload);
            gmReload.LoadGame();

            Assert.AreEqual(4, gmReload.CurrentObjectiveIndex);
            CollectionAssert.Contains(gmReload.ClaimedObjectiveIds, "obj_emitters_5");
            CollectionAssert.Contains(gmReload.ClaimedObjectiveIds, "obj_logistics_1");
            Assert.IsFalse(gmReload.IsObjectiveTrackCompleted);

            // Verifica preservazione durante ExecuteResetAndLoad (Quantum Reset)
            MethodInfo execReset = typeof(GameManager).GetMethod("ExecuteResetAndLoad", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(execReset);
            execReset.Invoke(gmReload, null);

            Assert.AreEqual(4, gmReload.CurrentObjectiveIndex, "Il Reset Quantistico deve preservare CurrentObjectiveIndex.");
            CollectionAssert.Contains(gmReload.ClaimedObjectiveIds, "obj_emitters_5", "Il Reset Quantistico deve preservare gli obiettivi già riscossi.");

            // Verifica azzeramento totale su Hard Reset (testiamo campi + ResetAllForHardReset senza cambiare scena in EditMode)
            gmReload.ResetAllTutorialObjectiveProgress();
            dm.ResetAllForHardReset();
            Assert.AreEqual(0, gmReload.CurrentObjectiveIndex);
            Assert.AreEqual(0, gmReload.ClaimedObjectiveIds.Count);
            Assert.IsFalse(gmReload.IsObjectiveTrackCompleted);
            Assert.AreEqual(0, dm.unlockedSlots, "Dopo Hard Reset gli slot sonda devono tornare a 0 fino a probe_dock Liv. 1.");
        }
        finally
        {
            SetStaticInstance(typeof(GameManager), prevGm);
            SetStaticInstance(typeof(OrbitalStationManager), prevOsm);
            SetStaticInstance(typeof(StationBonuses), prevSb);
            SetStaticInstance(typeof(DroneManager), prevDm);
            SetStaticInstance(typeof(ResearchManager), prevRm);
            SetStaticInstance(typeof(PlanetManager), prevPm);

            UnityEngine.Object.DestroyImmediate(goGm);
            UnityEngine.Object.DestroyImmediate(goGm2);
            UnityEngine.Object.DestroyImmediate(goDm);
        }
    }

    [Test]
    public void Test05_LiveEventBindingDoesNotRecurseOnAutoClaim()
    {
        var prevGm = GameManager.Instance;
        var prevOsm = OrbitalStationManager.Instance;
        var prevSb = StationBonuses.Instance;
        var prevDm = DroneManager.Instance;
        var prevRm = ResearchManager.Instance;
        var prevPm = PlanetManager.Instance;
        var prevTm = TutorialManager.Instance;

        GameObject goGm = new GameObject("Test_GM");
        GameObject goOsm = new GameObject("Test_OSM");
        GameObject goSb = new GameObject("Test_SB");
        GameObject goDm = new GameObject("Test_DM");
        GameObject goRm = new GameObject("Test_RM");
        GameObject goPm = new GameObject("Test_PM");
        GameObject goTm = new GameObject("Test_TM");

        try
        {
            GameManager gm = goGm.AddComponent<GameManager>();
            OrbitalStationManager osm = goOsm.AddComponent<OrbitalStationManager>();
            StationBonuses sb = goSb.AddComponent<StationBonuses>();
            DroneManager dm = goDm.AddComponent<DroneManager>();
            ResearchManager rm = goRm.AddComponent<ResearchManager>();
            PlanetManager pm = goPm.AddComponent<PlanetManager>();
            TutorialManager tm = goTm.AddComponent<TutorialManager>();

            SetStaticInstance(typeof(GameManager), gm);
            SetStaticInstance(typeof(OrbitalStationManager), osm);
            SetStaticInstance(typeof(StationBonuses), sb);
            SetStaticInstance(typeof(DroneManager), dm);
            SetStaticInstance(typeof(ResearchManager), rm);
            SetStaticInstance(typeof(PlanetManager), pm);
            SetStaticInstance(typeof(TutorialManager), tm);

            gm.LoadGame();
            osm.InitializeDatabase();
            rm.researchDatabase = new List<ResearchDefinition>(Resources.LoadAll<ResearchDefinition>("ResearchData"));
            rm.InitializeDatabase();
            pm.planets = Resources.LoadAll<PlanetData>("Planets").Where(p => p != null).OrderBy(p => p.requiredPlanetValue).ToList();
            pm.currentPlanetIndex = 0;

            tm.EnsureDefaultObjectivesConfigured();
            SetPrivateField(tm, "_currentStep", FTUEStep.Completed);

            // Simula il binding eventi attivo in Play Mode (OnEnable / InitializeObjectivePhase)
            MethodInfo bindMethod = typeof(TutorialManager).GetMethod("TryBindRuntimeEvents", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(bindMethod);
            bindMethod.Invoke(tm, null);

            int autoCompletedCount = 0;
            tm.OnObjectiveAutoCompleted += (_, __) => autoCompletedCount++;

            var capRes = rm.allResearches.First(r => r.id == "02_res_t1_cap");
            capRes.currentLevel = 2;
            rm.RecalculateAllResearches();
            gm.OverrideEmitterCount(5);
            SetPrivateField(gm, "currentTemperature", 0.85f);

            // Prima della fix, CoolDownTemperatureInstant invocava OnEconomyUpdated -> HandleProgressionSignal -> EvaluateObjectives -> StackOverflowException
            tm.EvaluateObjectives();

            Assert.AreEqual(0.85f, gm.CurrentTemperature, 0.0001f);
            Assert.AreEqual(1, autoCompletedCount);
            Assert.AreEqual("obj_logistics_1", tm.GetCurrentObjectiveSnapshot().currentObjective.id);

            // Verifica che anche il completamento in cascata con eventi attivi avanzi una sola volta senza ricorsione o premi extra
            BigDouble iridiumBefore = gm.PureIridium;
            var logRes = rm.allResearches.First(r => r.id == "03c_res_t1_log");
            logRes.currentLevel = 1;
            rm.RecalculateAllResearches();
            osm.GetPiece("mod_vault").currentLevel = 1;
            gm.RecordAsteroidDestroyed();

            tm.EvaluateObjectives();

            Assert.AreEqual(4, autoCompletedCount);
            Assert.AreEqual(iridiumBefore.ToDouble(), gm.PureIridium.ToDouble(), 0.01);
            Assert.AreEqual("obj_dock_1", tm.GetCurrentObjectiveSnapshot().currentObjective.id);

            MethodInfo unbindMethod = typeof(TutorialManager).GetMethod("UnbindRuntimeEvents", BindingFlags.NonPublic | BindingFlags.Instance);
            unbindMethod?.Invoke(tm, null);
        }
        finally
        {
            SetStaticInstance(typeof(GameManager), prevGm);
            SetStaticInstance(typeof(OrbitalStationManager), prevOsm);
            SetStaticInstance(typeof(StationBonuses), prevSb);
            SetStaticInstance(typeof(DroneManager), prevDm);
            SetStaticInstance(typeof(ResearchManager), prevRm);
            SetStaticInstance(typeof(PlanetManager), prevPm);
            SetStaticInstance(typeof(TutorialManager), prevTm);

            UnityEngine.Object.DestroyImmediate(goGm);
            UnityEngine.Object.DestroyImmediate(goOsm);
            UnityEngine.Object.DestroyImmediate(goSb);
            UnityEngine.Object.DestroyImmediate(goDm);
            UnityEngine.Object.DestroyImmediate(goRm);
            UnityEngine.Object.DestroyImmediate(goPm);
            UnityEngine.Object.DestroyImmediate(goTm);
        }
    }

    [Test]
    public void Test06_UnifiedFTUESnapshotsInPhase1()
    {
        var prevGm = GameManager.Instance;
        var prevTm = TutorialManager.Instance;

        GameObject goGm = new GameObject("Test_GM");
        GameObject goTm = new GameObject("Test_TM");

        try
        {
            GameManager gm = goGm.AddComponent<GameManager>();
            TutorialManager tm = goTm.AddComponent<TutorialManager>();
            SetStaticInstance(typeof(GameManager), gm);
            SetStaticInstance(typeof(TutorialManager), tm);

            gm.LoadGame();
            tm.EnsureDefaultObjectivesConfigured();

            // Prima dell'avvio della sequenza FTUE il widget resta nascosto
            SetPrivateField(tm, "_currentStep", FTUEStep.NotStarted);
            Assert.IsFalse(tm.GetCurrentObjectiveSnapshot().isVisible);

            // Passo 1 FTUE -> visibile in modalità Calibrazione 1/5 con hint integrato
            SetPrivateField(tm, "_currentStep", FTUEStep.TapEnergy);
            var snap1 = tm.GetCurrentObjectiveSnapshot();
            Assert.IsTrue(snap1.isVisible);
            Assert.IsTrue(snap1.isFTUEPhase);
            Assert.AreEqual("CALIBRAZIONE 1/5", snap1.stepCategoryLabel);
            Assert.AreEqual(0, snap1.stepIndex);
            Assert.AreEqual(5, snap1.totalSteps);
            Assert.IsFalse(string.IsNullOrEmpty(snap1.hintText));

            // Passo 5 FTUE (HoldOverdrive) -> progresso continuo 0..1
            SetPrivateField(tm, "_currentStep", FTUEStep.HoldOverdrive);
            SetPrivateField(tm, "_ftueHoldProgress", 0.5f);
            var snap5 = tm.GetCurrentObjectiveSnapshot();
            Assert.IsTrue(snap5.isVisible);
            Assert.IsTrue(snap5.isFTUEPhase);
            Assert.AreEqual("CALIBRAZIONE 5/5", snap5.stepCategoryLabel);
            Assert.AreEqual(0.5f, snap5.progressRatio, 0.001f);
            Assert.AreEqual("50%", snap5.progressLabel);

            // Passaggio a Fase 2 -> isFTUEPhase false e etichetta OBIETTIVO 1/10
            SetPrivateField(tm, "_currentStep", FTUEStep.Completed);
            var snapObj = tm.GetCurrentObjectiveSnapshot();
            Assert.IsTrue(snapObj.isVisible);
            Assert.IsFalse(snapObj.isFTUEPhase);
            Assert.AreEqual("OBIETTIVO 1/10", snapObj.stepCategoryLabel);
        }
        finally
        {
            SetStaticInstance(typeof(GameManager), prevGm);
            SetStaticInstance(typeof(TutorialManager), prevTm);
            UnityEngine.Object.DestroyImmediate(goGm);
            UnityEngine.Object.DestroyImmediate(goTm);
        }
    }

    private static void SetStaticInstance(Type managerType, object value)
    {
        PropertyInfo prop = managerType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(prop, $"Proprietà Instance non trovata su {managerType.Name}");
        MethodInfo setter = prop.GetSetMethod(true);
        Assert.IsNotNull(setter, $"Setter non trovato per {managerType.Name}.Instance");
        setter.Invoke(null, new[] { value });
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(field, $"Campo privato '{fieldName}' non trovato su {target.GetType().Name}");
        field.SetValue(target, value);
    }
}
#endif
