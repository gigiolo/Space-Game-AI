#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using BreakInfinity;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Test EditMode per il sistema unificato di destinazioni universali (Tier 1-5 e predisposizione 15+ Tier),
/// regola di sblocco all'80%, limiti di navigazione ai Tier popolati e persistenza SaveData.
/// </summary>
[TestFixture]
public class UniversalSectorsTestSuite
{
    private readonly List<SectorTargetSO> _createdSectors = new List<SectorTargetSO>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _createdSectors.Count; i++)
        {
            if (_createdSectors[i] != null)
            {
                UnityEngine.Object.DestroyImmediate(_createdSectors[i]);
            }
        }
        _createdSectors.Clear();
    }

    private SectorTargetSO CreateMockSector(string id, int tier, int requiredScans = 3, int associatedPlanetIndex = -1)
    {
        SectorTargetSO sector = ScriptableObject.CreateInstance<SectorTargetSO>();
        sector.id = id;
        sector.targetName = id;
        sector.tierDistanceLevel = tier;
        sector.requiredScans = requiredScans;
        sector.associatedPlanetIndex = associatedPlanetIndex;
        sector.fixedEnergyCost = "1000";
        _createdSectors.Add(sector);
        return sector;
    }

    private static void MarkCompleted(Dictionary<string, SectorProgressSaveData> db, SectorTargetSO sector, bool completed)
    {
        db[sector.id] = new SectorProgressSaveData
        {
            sectorId = sector.id,
            currentScans = completed ? Math.Max(1, sector.requiredScans) : 0,
            isCompleted = completed
        };
    }

    [Test]
    public void Test01_TierProgression_80PercentRule()
    {
        var db = new Dictionary<string, SectorProgressSaveData>();
        var emptyList = new List<SectorTargetSO>();

        // Tier vuoto (0/0) non deve risultare completato
        Assert.IsFalse(DroneManager.IsTierCompletedForUnlock(emptyList, db, 1));
        Assert.AreEqual(0f, DroneManager.GetTierCompletionRatio(emptyList, db, 1), 0.0001f);

        // Caso 3 settori: 2/3 = 66.7% (< 80%), 3/3 = 100% (>= 80%)
        var s1 = CreateMockSector("U_T1_A", 1);
        var s2 = CreateMockSector("U_T1_B", 1);
        var s3 = CreateMockSector("U_T1_C", 1);
        var list3 = new List<SectorTargetSO> { s1, s2, s3 };

        Assert.IsFalse(DroneManager.IsTierCompletedForUnlock(list3, db, 1));
        Assert.AreEqual(0f, DroneManager.GetTierCompletionRatio(list3, db, 1), 0.0001f);

        MarkCompleted(db, s1, true);
        MarkCompleted(db, s2, true);
        Assert.IsFalse(DroneManager.IsTierCompletedForUnlock(list3, db, 1));
        Assert.AreEqual(2f / 3f, DroneManager.GetTierCompletionRatio(list3, db, 1), 0.0001f);

        MarkCompleted(db, s3, true);
        Assert.IsTrue(DroneManager.IsTierCompletedForUnlock(list3, db, 1));
        Assert.AreEqual(1f, DroneManager.GetTierCompletionRatio(list3, db, 1), 0.0001f);

        // Caso 5 settori: 3/5 = 60% (< 80%), 4/5 = 80% (esatto)
        var s4 = CreateMockSector("U_T2_A", 2);
        var s5 = CreateMockSector("U_T2_B", 2);
        var s6 = CreateMockSector("U_T2_C", 2);
        var s7 = CreateMockSector("U_T2_D", 2);
        var s8 = CreateMockSector("U_T2_E", 2);
        var list5 = new List<SectorTargetSO> { s4, s5, s6, s7, s8 };

        MarkCompleted(db, s4, true);
        MarkCompleted(db, s5, true);
        MarkCompleted(db, s6, true);
        Assert.IsFalse(DroneManager.IsTierCompletedForUnlock(list5, db, 2));

        MarkCompleted(db, s7, true);
        Assert.IsTrue(DroneManager.IsTierCompletedForUnlock(list5, db, 2));
        Assert.AreEqual(0.8f, DroneManager.GetTierCompletionRatio(list5, db, 2), 0.0001f);
    }

    [Test]
    public void Test02_Navigation_LimitedToPopulatedTiers_AndSupports15Plus()
    {
        var db = new Dictionary<string, SectorProgressSaveData>();
        var sectors = new List<SectorTargetSO>();

        for (int t = 1; t <= 5; t++)
        {
            for (int i = 1; i <= 3; i++)
            {
                var sec = CreateMockSector($"U_T{t}_{i}", t);
                sectors.Add(sec);
                MarkCompleted(db, sec, true);
            }
        }

        const int maxTiers = DroneManager.DEFAULT_MAX_TIERS; // 15
        Assert.GreaterOrEqual(maxTiers, 15);
        Assert.AreEqual(5, DroneManager.GetHighestPopulatedTier(sectors, maxTiers));

        // Tier 1..5 popolati e sbloccati
        for (int t = 1; t <= 5; t++)
        {
            Assert.IsTrue(DroneManager.IsTierPopulated(sectors, t));
            Assert.IsTrue(DroneManager.CanNavigateToTier(sectors, db, t, maxTiers), $"Tier {t} dovrebbe essere navigabile");
        }

        // Tier 6..15 non popolati -> inaccessibili anche con Tier 5 al 100%
        for (int t = 6; t <= maxTiers; t++)
        {
            Assert.IsFalse(DroneManager.IsTierPopulated(sectors, t));
            Assert.IsFalse(DroneManager.CanNavigateToTier(sectors, db, t, maxTiers), $"Tier {t} non popolato deve restare bloccato");
        }
        Assert.AreEqual(5, DroneManager.GetHighestUnlockedPopulatedTier(sectors, db, maxTiers));

        // Aggiunta dinamica di un settore in Tier 6 -> diventa navigabile subito perché Tier 5 >= 80%
        var t6 = CreateMockSector("U_T6_1", 6);
        sectors.Add(t6);
        Assert.AreEqual(6, DroneManager.GetHighestPopulatedTier(sectors, maxTiers));
        Assert.IsTrue(DroneManager.CanNavigateToTier(sectors, db, 6, maxTiers));
        Assert.AreEqual(6, DroneManager.GetHighestUnlockedPopulatedTier(sectors, db, maxTiers));

        // Rimozione completamento su Tier 4 -> Tier 4 < 80% blocca sia Tier 5 che Tier 6 (catena sequenziale)
        MarkCompleted(db, sectors[9], false);  // U_T4_1
        MarkCompleted(db, sectors[10], false); // U_T4_2 -> 1/3 = 33%
        Assert.IsTrue(DroneManager.CanNavigateToTier(sectors, db, 4, maxTiers));
        Assert.IsFalse(DroneManager.CanNavigateToTier(sectors, db, 5, maxTiers));
        Assert.IsFalse(DroneManager.CanNavigateToTier(sectors, db, 6, maxTiers));
        Assert.AreEqual(4, DroneManager.GetHighestUnlockedPopulatedTier(sectors, db, maxTiers));

        // Ripristino Tier 4 + popolamento fino al Tier 15 -> 15+ Tier completamente supportati
        MarkCompleted(db, sectors[9], true);
        MarkCompleted(db, sectors[10], true);
        MarkCompleted(db, t6, true);
        for (int t = 7; t <= 15; t++)
        {
            var sec = CreateMockSector($"U_T{t}_1", t);
            sectors.Add(sec);
            if (t < 15) MarkCompleted(db, sec, true);
        }

        Assert.AreEqual(15, DroneManager.GetHighestPopulatedTier(sectors, maxTiers));
        Assert.IsTrue(DroneManager.CanNavigateToTier(sectors, db, 15, maxTiers));
        Assert.IsFalse(DroneManager.CanNavigateToTier(sectors, db, 16, maxTiers));
        Assert.AreEqual(15, DroneManager.GetHighestUnlockedPopulatedTier(sectors, db, maxTiers));
    }

    [Test]
    public void Test03_ScalingAndPeriods_Support15PlusTiers()
    {
        Assert.AreEqual(1f, HolographicMap3DController.GetTierScaleMultiplier(1), 0.0001f);
        Assert.AreEqual(10f, HolographicMap3DController.GetTierScaleMultiplier(2), 0.0001f);
        Assert.AreEqual(100f, HolographicMap3DController.GetTierScaleMultiplier(3), 0.0001f);
        Assert.AreEqual(1000f, HolographicMap3DController.GetTierScaleMultiplier(4), 0.0001f);
        Assert.AreEqual(10000f, HolographicMap3DController.GetTierScaleMultiplier(5), 0.0001f);

        for (int tier = 1; tier <= 15; tier++)
        {
            float scale = HolographicMap3DController.GetTierScaleMultiplier(tier);
            Assert.IsFalse(float.IsNaN(scale) || float.IsInfinity(scale));
            Assert.Greater(scale, 0f);
            Assert.LessOrEqual(scale, 10000f); // Capped per stabilità numerica float32 su Tier 5+

            float period = HolographicOrbitRenderer.GetPlayerBasePeriod(tier);
            Assert.IsFalse(float.IsNaN(period) || float.IsInfinity(period));
            Assert.Greater(period, 0f);
        }
    }

    [Test]
    public void Test04_SaveData_PreservesSectorProgressAcrossResetAndPlanets()
    {
        SaveData original = new SaveData
        {
            currentPlanetIndex = 3,
            sectorProgresses = new List<SectorProgressSaveData>
            {
                new SectorProgressSaveData
                {
                    sectorId = "Sector_U_T1_01",
                    currentScans = 2,
                    isCompleted = true,
                    currentColonizationProbes = 2,
                    isColonized = true,
                    assignedTargetSectorId = "Sector_U_T2_01",
                    accumulatedLocalEnergy = "1250000",
                    dysonSphereProgress = 0.5f,
                    isWormholeOpen = false
                },
                new SectorProgressSaveData
                {
                    sectorId = "Sector_U_T5_03",
                    currentScans = 7,
                    isCompleted = true,
                    isColonized = true,
                    dysonSphereProgress = 1f,
                    isWormholeOpen = true
                }
            }
        };

        string json = JsonUtility.ToJson(original);
        SaveData restored = JsonUtility.FromJson<SaveData>(json);

        Assert.IsNotNull(restored);
        Assert.IsNotNull(restored.sectorProgresses);
        Assert.AreEqual(2, restored.sectorProgresses.Count);

        var db = new Dictionary<string, SectorProgressSaveData>();
        foreach (var entry in restored.sectorProgresses)
        {
            db[entry.sectorId] = entry;
        }

        Assert.IsTrue(db.ContainsKey("Sector_U_T1_01"));
        Assert.IsTrue(db["Sector_U_T1_01"].isCompleted);
        Assert.IsTrue(db["Sector_U_T1_01"].isColonized);
        Assert.AreEqual("Sector_U_T2_01", db["Sector_U_T1_01"].assignedTargetSectorId);
        Assert.AreEqual("1250000", db["Sector_U_T1_01"].accumulatedLocalEnergy);

        Assert.IsTrue(db.ContainsKey("Sector_U_T5_03"));
        Assert.IsTrue(db["Sector_U_T5_03"].isWormholeOpen);
        Assert.AreEqual(1f, db["Sector_U_T5_03"].dysonSphereProgress, 0.0001f);
    }

    [Test]
    public void Test05_UniversalAssetsInResources_Integrity()
    {
        SectorTargetSO[] universal = Resources.LoadAll<SectorTargetSO>("Sectors/Universal");
        Assert.IsNotNull(universal);
        Assert.AreEqual(15, universal.Length, "Devono esistere esattamente 15 asset universali (3 per Tier 1-5)");

        var legacyCheck = Resources.LoadAll<SectorTargetSO>("Sectors/Planet_1");
        Assert.AreEqual(0, legacyCheck != null ? legacyCheck.Length : 0, "I vecchi settori Planet_1 non devono più esistere");

        var tierCounts = new Dictionary<int, int>();
        var coveredTheories = new HashSet<string>();
        var coveredChapters = new HashSet<string>();

        foreach (var s in universal)
        {
            Assert.IsNotNull(s);
            Assert.IsFalse(string.IsNullOrEmpty(s.id));
            Assert.IsTrue(s.id.StartsWith("Sector_U_"), $"ID non universale: {s.id}");
            Assert.AreEqual(-1, s.associatedPlanetIndex, $"{s.id} deve avere associatedPlanetIndex == -1");
            Assert.GreaterOrEqual(s.tierDistanceLevel, 1);
            Assert.LessOrEqual(s.tierDistanceLevel, 5);
            Assert.Greater(BigDouble.Parse(s.fixedEnergyCost), BigDouble.Zero);

            if (!tierCounts.ContainsKey(s.tierDistanceLevel)) tierCounts[s.tierDistanceLevel] = 0;
            tierCounts[s.tierDistanceLevel]++;

            if (s.theoryPool != null)
            {
                foreach (var item in s.theoryPool)
                {
                    if (item != null && item.theory != null && !string.IsNullOrEmpty(item.theory.id))
                        coveredTheories.Add(item.theory.id);
                }
            }
            if (s.unlockedStoryChapter != null && !string.IsNullOrEmpty(s.unlockedStoryChapter.chapterId))
            {
                coveredChapters.Add(s.unlockedStoryChapter.chapterId);
            }
        }

        for (int t = 1; t <= 5; t++)
        {
            Assert.IsTrue(tierCounts.ContainsKey(t) && tierCounts[t] == 3, $"Il Tier {t} deve avere 3 destinazioni universali");
        }

        var allTheories = Resources.LoadAll<PhysicalTheorySO>("Physical_Theory");
        foreach (var th in allTheories)
        {
            Assert.IsTrue(coveredTheories.Contains(th.id), $"Teoria fisica mancante nei settori universali: {th.id}");
        }

        var allChapters = Resources.LoadAll<StoryChapterSO>("Story_chapters");
        foreach (var ch in allChapters)
        {
            Assert.IsTrue(coveredChapters.Contains(ch.chapterId), $"Capitolo storia mancante nei settori universali: {ch.chapterId}");
        }
    }

    [Test]
    public void Test06_CoreSystemsPrefab_Integrity()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab");
        Assert.IsNotNull(prefab, "Core_Systems.prefab non trovato");

        DroneManager dm = prefab.GetComponentInChildren<DroneManager>(true);
        Assert.IsNotNull(dm, "DroneManager mancante in Core_Systems.prefab");
        Assert.IsNotNull(dm.allSectors);
        Assert.AreEqual(15, dm.allSectors.Count, "Core_Systems.prefab deve avere 15 settori universali");
        foreach (var sec in dm.allSectors)
        {
            Assert.IsNotNull(sec, "Riferimento nullo in DroneManager.allSectors");
            Assert.IsTrue(sec.id.StartsWith("Sector_U_"), $"Settore non universale nel prefab: {sec.id}");
        }

        var allTheories = Resources.LoadAll<PhysicalTheorySO>("Physical_Theory");
        Assert.IsNotNull(dm.allTheories);
        var prefabTheoryIds = new HashSet<string>();
        foreach (var th in dm.allTheories)
        {
            if (th != null && !string.IsNullOrEmpty(th.id)) prefabTheoryIds.Add(th.id);
        }
        foreach (var th in allTheories)
        {
            Assert.IsTrue(prefabTheoryIds.Contains(th.id), $"Teoria fisica mancante in Core_Systems.prefab DroneManager.allTheories: {th.id}");
        }

        HolographicMap3DController holo = prefab.GetComponentInChildren<HolographicMap3DController>(true);
        Assert.IsNotNull(holo, "HolographicMap3DController mancante in Core_Systems.prefab");
        Assert.GreaterOrEqual(holo.maxTiers, DroneManager.DEFAULT_MAX_TIERS);
    }

    [Test]
    public void Test07_TierButtonNameParsing_Supports15PlusTiers()
    {
        var method = typeof(HolographicMap3DController).GetMethod(
            "TryParseExplicitTierButtonName",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        Assert.IsNotNull(method);

        bool Parse(string name, out int parsedTier)
        {
            object[] args = new object[] { name.ToLowerInvariant(), 15, 0 };
            bool ok = (bool)method.Invoke(null, args);
            parsedTier = (int)args[2];
            return ok;
        }

        Assert.IsTrue(Parse("Tier1", out int t) && t == 1);
        Assert.IsTrue(Parse("BTN_Tier_15", out t) && t == 15);
        Assert.IsTrue(Parse("Tier 7", out t) && t == 7);
        Assert.IsTrue(Parse("Fascia-12", out t) && t == 12);
        Assert.IsTrue(Parse("Btn_T5", out t) && t == 5);
        Assert.IsFalse(Parse("Btn_PrevPlanet", out _));
        Assert.IsFalse(Parse("Btn_NextPlanet", out _));
        Assert.IsFalse(Parse("Planet1", out _));
        Assert.IsFalse(Parse("Tier16", out _));
    }

    [Test]
    public void Test08_HeliocentricLaunchWindow_IsBackShiftedFromStarAureliaAxis()
    {
        GameObject go = new GameObject("TestOrbitRenderer");
        SectorTargetSO sector = ScriptableObject.CreateInstance<SectorTargetSO>();
        try
        {
            var orbit = go.AddComponent<HolographicOrbitRenderer>();
            orbit.starDirection = new Vector3(-0.35f, 0f, 0.936f);
            orbit.launchWindowHalfSpanDegrees = 30f;
            orbit.launchWindowMaxBackShiftDegrees = 15f;

            Vector3 dir = orbit.starDirection.normalized;
            float playerAngleDeg = Mathf.Repeat(Mathf.Atan2(-dir.z, -dir.x) * Mathf.Rad2Deg, 360f);

            // Caso 1: Volo lungo (si arresta al massimo arretramento configurato, sia per orbite interne che esterne)
            sector.id = "Test_T2_Long";
            sector.tierDistanceLevel = 2;
            sector.durationSeconds = 120;
            sector.heliocentricOrbitRelation = SectorTargetSO.HeliocentricOrbitRelation.External;
            orbit.Setup(sector, null, 2, 0, 3, null);

            float idealExternal = orbit.GetIdealLaunchWindowAngleDeg();
            float deltaExternal = Mathf.DeltaAngle(playerAngleDeg, idealExternal);
            Assert.AreEqual(-15f, deltaExternal, 0.05f);

            sector.heliocentricOrbitRelation = SectorTargetSO.HeliocentricOrbitRelation.Internal;
            orbit.Setup(sector, null, 2, 0, 3, null);
            float idealInternal = orbit.GetIdealLaunchWindowAngleDeg();
            float deltaInternal = Mathf.DeltaAngle(playerAngleDeg, idealInternal);
            Assert.AreEqual(-15f, deltaInternal, 0.05f);

            // Verifica coerenza IsLaunchWindowOpen: appena entrato, dentro e appena fuori
            float omega = 360f / orbit.orbitalPeriodSeconds;
            float currentBase = orbit.GetCurrentOrbitalAngleDeg();

            orbit.currentAnomalyDegrees = Mathf.Repeat(orbit.currentAnomalyDegrees + Mathf.DeltaAngle(currentBase, idealInternal), 360f);
            Assert.IsTrue(orbit.IsLaunchWindowOpen(out float waitOpen, out float winDur));
            Assert.AreEqual(0f, waitOpen, 0.001f);
            Assert.AreEqual(60f / omega, winDur, 0.05f);

            // Appena prima dell'ingresso nella finestra (10 gradi prima di idealInternal - halfSpan)
            float beforeEntrance = Mathf.Repeat(idealInternal - orbit.launchWindowHalfSpanDegrees - 10f, 360f);
            orbit.currentAnomalyDegrees = Mathf.Repeat(orbit.currentAnomalyDegrees + Mathf.DeltaAngle(orbit.GetCurrentOrbitalAngleDeg(), beforeEntrance), 360f);
            Assert.IsFalse(orbit.IsLaunchWindowOpen(out float waitBefore, out _));
            Assert.AreEqual(10f / omega, waitBefore, 0.1f);

            // Caso 2: Volo molto rapido (arretramento proporzionale a omega * durata / 2 < maxBackShift)
            sector.durationSeconds = 4;
            orbit.Setup(sector, null, 2, 0, 3, null);
            float expectedFastShift = (360f / orbit.orbitalPeriodSeconds) * 2f;
            float idealFast = orbit.GetIdealLaunchWindowAngleDeg();
            Assert.AreEqual(-expectedFastShift, Mathf.DeltaAngle(playerAngleDeg, idealFast), 0.1f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(sector);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
#endif
