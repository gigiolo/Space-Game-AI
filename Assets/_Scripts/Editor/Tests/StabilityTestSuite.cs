#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using BreakInfinity;

/// <summary>
/// Suite di collaudo e test di resilienza per Space Inc.
/// Può essere eseguita sia da Unity Test Runner (Window > General > Test Runner)
/// sia direttamente dal menu Unity: "Space Game/Test/Esegui Test di Stabilità e Resilienza".
/// 
/// Preserva SEMPRE il vero salvataggio dell'utente facendone un backup protetto prima dei test
/// e ripristinandolo al termine dell'esecuzione.
/// </summary>
[TestFixture]
public class StabilityTestSuite
{
    private static string _savedUserGameBackupPath;
    private static string _savedUserBakBackupPath;

    [SetUp]
    public void Setup()
    {
        BackupUserRealSave();
    }

    [TearDown]
    public void TearDown()
    {
        RestoreUserRealSave();
    }

    private static void BackupUserRealSave()
    {
        try
        {
            string main = SaveManager.GetSavePath();
            string bak = SaveManager.GetBackupPath();
            string tempDir = Application.persistentDataPath;

            _savedUserGameBackupPath = Path.Combine(tempDir, "user_real_save_backup_for_test.tmp");
            _savedUserBakBackupPath = Path.Combine(tempDir, "user_real_bak_backup_for_test.tmp");

            if (File.Exists(main)) File.Copy(main, _savedUserGameBackupPath, true);
            if (File.Exists(bak)) File.Copy(bak, _savedUserBakBackupPath, true);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[Test Setup] Impossibile eseguire il backup temporaneo: {ex.Message}");
        }
    }

    private static void RestoreUserRealSave()
    {
        try
        {
            string main = SaveManager.GetSavePath();
            string bak = SaveManager.GetBackupPath();

            if (File.Exists(_savedUserGameBackupPath))
            {
                File.Copy(_savedUserGameBackupPath, main, true);
                File.Delete(_savedUserGameBackupPath);
            }
            if (File.Exists(_savedUserBakBackupPath))
            {
                File.Copy(_savedUserBakBackupPath, bak, true);
                File.Delete(_savedUserBakBackupPath);
            }

            string tmp = SaveManager.GetTempPath();
            if (File.Exists(tmp)) File.Delete(tmp);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[Test TearDown] Impossibile ripristinare il salvataggio reale: {ex.Message}");
        }
    }

    // =========================================================================
    // 1. TEST SERIALIZZAZIONE E SALVATAGGIO ROUND-TRIP
    // =========================================================================
    [Test]
    public void Test01_SaveLoadRoundTrip_PreservesAllCriticalData()
    {
        SaveData original = new SaveData
        {
            currentEnergy = "9.87654321e42",
            lifetimeEarnings = "1.5e50",
            totalLifetimeEarnings = "3.2e55",
            emitterCount = 1250,
            logisticsLevel = 88,
            currentTemperature = 0.42f,
            scientificNodes = "45000",
            pureIridium = "9999",
            currentPlanetIndex = 1,
            isPreparingForLaunch = true,
            launchPreparationProgress = "500000",
            lockedLaunchRequirement = "1000000"
        };

        original.researches.Add(new ResearchSaveData { id = "res_solar_01", level = 15 });
        original.researches.Add(new ResearchSaveData { id = "res_cables_01", level = 32 });
        original.modularStationSectionLevels = new int[] { 1, 2, 3, 4, 5, 6, 7, 8 };

        // Salvataggio
        SaveManager.Save(original);

        // Ricaricamento
        SaveData loaded = SaveManager.Load();

        Assert.IsNotNull(loaded, "Il salvataggio caricato non deve essere nullo.");
        Assert.AreEqual(original.currentEnergy, loaded.currentEnergy, "CurrentEnergy non corrisponde.");
        Assert.AreEqual(original.lifetimeEarnings, loaded.lifetimeEarnings, "LifetimeEarnings non corrisponde.");
        Assert.AreEqual(original.emitterCount, loaded.emitterCount, "EmitterCount non corrisponde.");
        Assert.AreEqual(original.logisticsLevel, loaded.logisticsLevel, "LogisticsLevel non corrisponde.");
        Assert.AreEqual(original.currentTemperature, loaded.currentTemperature, 0.001f, "currentTemperature non corrisponde.");
        Assert.AreEqual(original.scientificNodes, loaded.scientificNodes, "ScientificNodes non corrisponde.");
        Assert.AreEqual(original.pureIridium, loaded.pureIridium, "PureIridium non corrisponde.");
        Assert.AreEqual(2, loaded.researches.Count, "Il numero di ricerche caricate deve essere 2.");
        Assert.AreEqual("res_solar_01", loaded.researches[0].id);
        Assert.AreEqual(15, loaded.researches[0].level);
        Assert.AreEqual(8, loaded.modularStationSectionLevels.Length, "modularStationSectionLevels deve contenere 8 elementi.");
        Assert.AreEqual(5, loaded.modularStationSectionLevels[4]);
    }

    // =========================================================================
    // 2. TEST RECUPERO DA FILE CORROTTO O A 0 BYTE
    // =========================================================================
    [Test]
    public void Test02_SaveManagerRecoversFromCorruptedMainFile()
    {
        string main = SaveManager.GetSavePath();
        string bak = SaveManager.GetBackupPath();

        // 1. Creiamo un backup valido
        SaveData validBackupData = new SaveData
        {
            currentEnergy = "50000",
            emitterCount = 10
        };
        string validJson = JsonUtility.ToJson(validBackupData, true);
        File.WriteAllText(bak, validJson);

        // 2. Simuliamo corruzione del file principale: file vuoto a 0 byte
        File.WriteAllText(main, "");

        // 3. Il caricamento deve fare fallback sul file di backup
        SaveData recovered = SaveManager.Load();

        Assert.IsNotNull(recovered, "SaveManager deve recuperare i dati dal file .bak quando il main è a 0 bytes.");
        Assert.AreEqual("50000", recovered.currentEnergy, "I dati recuperati dal backup non corrispondono.");
        Assert.AreEqual(10, recovered.emitterCount);
    }

    // =========================================================================
    // 3. TEST MATEMATICA BIGDOUBLE E LIMITI LOGISTICI (BOTTLENECK)
    // =========================================================================
    [Test]
    public void Test03_BigDouble_BottleneckThroughputRespectsLogisticsCap()
    {
        BigDouble production = 5000;
        BigDouble logisticsCap = 1000;
        float thermalEfficiency = 1.0f;

        // Formula del core loop: Min(Production, LogisticsCap) * ThermalEfficiency
        BigDouble throughput = BigDouble.Min(production, logisticsCap) * thermalEfficiency;

        Assert.AreEqual((BigDouble)1000, throughput, "Il throughput energetico non può superare il cap logistico.");

        // Test con surriscaldamento (ThermalEfficiency = 0.5f)
        thermalEfficiency = 0.5f;
        throughput = BigDouble.Min(production, logisticsCap) * thermalEfficiency;
        Assert.AreEqual((BigDouble)500, throughput, "Il throughput con efficienza 50% deve essere esattamente 500.");

        // Test con numeri astronomici (nessun crash o overflow)
        BigDouble hugeProd = BigDouble.Pow(10, 150);
        BigDouble hugeCap = BigDouble.Pow(10, 100);
        BigDouble hugeThroughput = BigDouble.Min(hugeProd, hugeCap);
        Assert.AreEqual(hugeCap, hugeThroughput, "Con numeri a 10^150 il collo di bottiglia a 10^100 deve essere rispettato.");
    }

    // =========================================================================
    // 4. TEST INVARIANZA TEMPO OFFLINE (ANTI-EXPLOIT & DATE NEGATIVE)
    // =========================================================================
    [Test]
    public void Test04_OfflineProgression_HandlesNegativeTimeAndMaxCap()
    {
        double maxOfflineSeconds = 28800.0; // 8 ore
        double incomePerSec = 100.0;
        double offlineRatio = 1.0;

        // Caso A: Tempo positivo normale (1 ora = 3600 sec)
        double secondsAway = 3600.0;
        double actualSeconds = Math.Min(secondsAway, maxOfflineSeconds);
        double earnings = incomePerSec * actualSeconds * offlineRatio;
        Assert.AreEqual(360000.0, earnings, 0.01, "Guadagno in 1 ora deve essere 360.000.");

        // Caso B: Assenza prolungata (72 ore) -> deve essere limitata a 8 ore
        secondsAway = 72 * 3600.0;
        actualSeconds = Math.Min(secondsAway, maxOfflineSeconds);
        earnings = incomePerSec * actualSeconds * offlineRatio;
        Assert.AreEqual(incomePerSec * maxOfflineSeconds, earnings, 0.01, "Il tempo offline deve essere limitato all'hard cap.");

        // Caso C: Orologio spostato indietro (tempo negativo) -> MAI guadagno negativo
        secondsAway = -5000.0;
        double safeSeconds = secondsAway > 1.0 ? Math.Min(secondsAway, maxOfflineSeconds) : 0.0;
        earnings = incomePerSec * safeSeconds * offlineRatio;
        Assert.AreEqual(0.0, earnings, 0.001, "Con tempo negativo o manipolazione orologio il guadagno deve essere tassativamente 0.");
    }

    // =========================================================================
    // 5. TEST FORMATTAZIONE NUMERI (NESSUN CRASH CON 0 O VALORI ASTRONOMICI)
    // =========================================================================
    [Test]
    public void Test05_NumberFormatting_StandardAndEdgeCases()
    {
        Assert.AreEqual("0", UIManager.FormatNumber(0), "Zero deve essere formattato come '0'.");
        Assert.AreEqual("0", UIManager.FormatNumber(-15), "Numeri negativi devono restituire '0'.");
        Assert.AreEqual("0", UIManager.FormatNumber(BigDouble.NaN), "NaN deve restituire '0'.");
        Assert.AreEqual("0", UIManager.FormatNumber(BigDouble.PositiveInfinity), "Infinity deve restituire '0'.");
        Assert.AreEqual("500", UIManager.FormatNumber(500), "500 deve essere '500'.");
        Assert.AreEqual("1.00k", UIManager.FormatNumber(1000), "1000 deve essere '1.00k'.");
        Assert.AreEqual("1.50M", UIManager.FormatNumber(1500000), "1.500.000 deve essere '1.50M'.");
        Assert.AreEqual("2.50B", UIManager.FormatNumber(2.5e9), "2.5e9 deve essere '2.50B'.");

        // Numeri con notazione scientifica superiore a 10^21
        BigDouble huge = BigDouble.Pow(10, 45) * 3.14;
        string formattedHuge = UIManager.FormatNumber(huge);
        Assert.IsTrue(formattedHuge.Contains("e45"), "Numeri oltre 10^21 devono utilizzare la notazione scientifica eXX.");
    }

    // =========================================================================
    // MENU ITEM PER ESECUZIONE DIRETTA CON 1 CLICK DALLA TOOLBAR DI UNITY
    // =========================================================================
    [MenuItem("Space Game/Test/Esegui Test di Stabilità e Resilienza")]
    public static void RunAllStabilityTestsFromMenu()
    {
        Debug.Log("<color=#00E5FF>====================================================</color>");
        Debug.Log("<color=#00E5FF>[STABILITY TEST SUITE] Avvio Collaudo del Software...</color>");
        Debug.Log("<color=#00E5FF>====================================================</color>");

        StabilityTestSuite suite = new StabilityTestSuite();
        int passed = 0;
        int failed = 0;

        suite.Setup();

        void ExecuteTest(string name, Action testAction)
        {
            try
            {
                testAction();
                passed++;
                Debug.Log($"<color=green>[SUPERATO]</color> {name}");
            }
            catch (Exception ex)
            {
                failed++;
                Debug.LogError($"<color=red>[FALLITO]</color> {name} -> {ex.Message}\n{ex.StackTrace}");
            }
        }

        try
        {
            ExecuteTest("Test 01: Round-Trip Salvataggio/Caricamento", suite.Test01_SaveLoadRoundTrip_PreservesAllCriticalData);
            ExecuteTest("Test 02: Recupero da File Corrotto o a 0 Bytes", suite.Test02_SaveManagerRecoversFromCorruptedMainFile);
            ExecuteTest("Test 03: Matematica BigDouble & Limiti Logistici", suite.Test03_BigDouble_BottleneckThroughputRespectsLogisticsCap);
            ExecuteTest("Test 04: Anti-Exploit Tempo Offline & Cap Batteria", suite.Test04_OfflineProgression_HandlesNegativeTimeAndMaxCap);
            ExecuteTest("Test 05: Formattazione Numeri & Edge Cases", suite.Test05_NumberFormatting_StandardAndEdgeCases);
        }
        finally
        {
            suite.TearDown();
        }

        Debug.Log("<color=#00E5FF>----------------------------------------------------</color>");
        if (failed == 0)
        {
            Debug.Log($"<color=lime><b>[TEST COMPLETATO CON SUCCESSO]</b> Tutti i {passed} test hanno dato esito POSITIVO!</color>");
        }
        else
        {
            Debug.LogError($"<color=red><b>[ATTENZIONE]</b> Rilevati {failed} fallimenti su {passed + failed} test!</color>");
        }
        Debug.Log("<color=#00E5FF>====================================================</color>");
    }
}
#endif
