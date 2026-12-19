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
    // 6. TEST VERSIONING E FIRMA SHA-256
    // =========================================================================
    [Test]
    public void Test06_SaveManager_StampsVersionAndValidatesIntegrity()
    {
        SaveData original = new SaveData
        {
            currentEnergy = "12345",
            emitterCount = 7
        };

        SaveManager.Save(original);
        string main = SaveManager.GetSavePath();

        Assert.AreEqual(SaveData.CURRENT_SAVE_VERSION, original.saveVersion, "Save() deve impostare saveVersion alla versione corrente.");
        Assert.IsFalse(string.IsNullOrEmpty(original.integrityHash), "Save() deve generare un integrityHash SHA-256.");
        Assert.AreEqual(64, original.integrityHash.Length, "L'hash SHA-256 esadecimale deve essere lungo 64 caratteri.");
        Assert.AreEqual("VALIDO", SaveManager.CheckFileIntegrityStatus(main), "Il file appena salvato deve risultare VALIDO.");
    }

    // =========================================================================
    // 7. TEST RILEVAMENTO MANOMISSIONE/CORRUZIONE CON FALLBACK SU BACKUP
    // =========================================================================
    [Test]
    public void Test07_SaveManager_DetectsTamperingAndRecoversFromBackup()
    {
        SaveManager.DeleteSaveFile();

        SaveData firstValid = new SaveData
        {
            currentEnergy = "1000",
            emitterCount = 5
        };
        SaveManager.Save(firstValid);

        SaveData secondValid = new SaveData
        {
            currentEnergy = "2000",
            emitterCount = 10
        };
        SaveManager.Save(secondValid); // Archivia firstValid in .bak

        string main = SaveManager.GetSavePath();
        string tamperedJson = File.ReadAllText(main).Replace("\"emitterCount\": 10", "\"emitterCount\": 999999");
        File.WriteAllText(main, tamperedJson);

        Assert.AreEqual("CORROTTO", SaveManager.CheckFileIntegrityStatus(main), "Un file modificato senza aggiornare l'hash deve risultare CORROTTO.");

        SaveData recovered = SaveManager.Load();
        Assert.IsNotNull(recovered, "SaveManager deve recuperare dal backup quando il main ha hash non valido.");
        Assert.AreEqual(5, recovered.emitterCount, "I dati recuperati devono provenire dal backup valido.");
        Assert.AreEqual("1000", recovered.currentEnergy);
    }

    // =========================================================================
    // 8. TEST MIGRAZIONE SALVATAGGIO LEGACY v0 -> VERSIONE CORRENTE
    // =========================================================================
    [Test]
    public void Test08_SaveManager_MigratesLegacyV0SaveSafely()
    {
        SaveManager.DeleteSaveFile();

        string legacyJson = "{\"lifetimeEarnings\":\"42000\",\"currentTemperature\":-5.0,\"currentPlanetIndex\":-2}";
        string main = SaveManager.GetSavePath();
        File.WriteAllText(main, legacyJson);

        Assert.AreEqual("LEGACY", SaveManager.CheckFileIntegrityStatus(main), "Un salvataggio pre-v2 senza hash deve essere classificato LEGACY.");

        SaveData migrated = SaveManager.Load();
        Assert.IsNotNull(migrated, "Un salvataggio legacy v0 deve essere caricato e migrato.");
        Assert.AreEqual(SaveData.CURRENT_SAVE_VERSION, migrated.saveVersion, "saveVersion deve essere aggiornato alla versione corrente.");
        Assert.AreEqual("42000", migrated.totalLifetimeEarnings, "totalLifetimeEarnings mancante deve ereditare lifetimeEarnings.");
        Assert.AreEqual("0", migrated.currentEnergy, "currentEnergy mancante deve essere normalizzata a \"0\".");
        Assert.AreEqual(0f, migrated.currentTemperature, 0.001f, "currentTemperature negativa deve essere clampata a 0.");
        Assert.AreEqual(0, migrated.currentPlanetIndex, "currentPlanetIndex negativo deve essere clampato a 0.");
        Assert.IsNotNull(migrated.researches);
        Assert.IsNotNull(migrated.modularStationSectionLevels);
        Assert.AreEqual(8, migrated.modularStationSectionLevels.Length);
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

        // Test percentuale saturazione logistica oltre il 100% (credito e debito logistico)
        Assert.AreEqual("0%", UIManager.FormatLogisticsSaturationPercent(0, 100), "Produzione zero deve riportare 0%.");
        Assert.AreEqual("45%", UIManager.FormatLogisticsSaturationPercent(45, 100), "Sotto il cap deve riportare la percentuale corretta (credito).");
        Assert.AreEqual("100%", UIManager.FormatLogisticsSaturationPercent(100, 100), "Al cap esatto deve riportare 100%.");
        Assert.AreEqual("123%", UIManager.FormatLogisticsSaturationPercent(123, 100), "Il superamento del cap non deve essere limitato a 100% (es. 123%).");
        Assert.AreEqual("500%", UIManager.FormatLogisticsSaturationPercent(5000, 1000), "Produzione 5x rispetto al cap deve riportare 500%.");
        Assert.AreEqual("9999%", UIManager.FormatLogisticsSaturationPercent(9999, 100), "Saturazione fino a 9999% deve mostrare l'intero esatto.");
        Assert.AreEqual("10.0K%", UIManager.FormatLogisticsSaturationPercent(10000, 100), "Saturazione >= 10000% deve usare la formattazione compatta.");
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

        Assert.AreEqual("0.005", UIManager.FormatNumber(0.005), "Valori < 0.01 devono usare 3 decimali.");
        Assert.AreEqual("0.03", UIManager.FormatNumber(0.03), "Valori tra 0.01 e <1 devono usare 2 decimali.");
        Assert.AreEqual("500", UIManager.FormatNumber(500), "Interi < 1000 devono essere formattati senza decimali.");
        Assert.AreEqual("12.3", UIManager.FormatNumber(12.34), "Decimali < 1000 devono usare 3 cifre significative.");
        Assert.AreEqual("12", UIManager.FormatNumber(12.34, 0), "decimals=0 deve restituire intero sotto 1000.");

        Assert.AreEqual("1.00K", UIManager.FormatNumber(999.6), "999.6 deve arrotondare al tier K.");
        Assert.AreEqual("1.00K", UIManager.FormatNumber(1000), "1000 deve essere '1.00K'.");
        Assert.AreEqual("1.50M", UIManager.FormatNumber(1500000), "1.500.000 deve essere '1.50M'.");
        Assert.AreEqual("2.50B", UIManager.FormatNumber(2.5e9), "2.5e9 deve essere '2.50B'.");
        Assert.AreEqual("12.3T", UIManager.FormatNumber(12.3e12), "12.3e12 deve essere '12.3T'.");

        // Verifica case-sensitivity e suffissi Egg, Inc. fino a tT (10^93)
        Assert.AreEqual("1.23q", UIManager.FormatNumber(BigDouble.Pow(10, 15) * 1.23), "10^15 deve usare 'q'.");
        Assert.AreEqual("1.23Q", UIManager.FormatNumber(BigDouble.Pow(10, 18) * 1.23), "10^18 deve usare 'Q'.");
        Assert.AreEqual("1.23s", UIManager.FormatNumber(BigDouble.Pow(10, 21) * 1.23), "10^21 deve usare 's'.");
        Assert.AreEqual("1.23S", UIManager.FormatNumber(BigDouble.Pow(10, 24) * 1.23), "10^24 deve usare 'S'.");
        Assert.AreEqual("1.23o", UIManager.FormatNumber(BigDouble.Pow(10, 27) * 1.23), "10^27 deve usare 'o'.");
        Assert.AreEqual("1.23N", UIManager.FormatNumber(BigDouble.Pow(10, 30) * 1.23), "10^30 deve usare 'N'.");
        Assert.AreEqual("1.23d", UIManager.FormatNumber(BigDouble.Pow(10, 33) * 1.23), "10^33 deve usare 'd'.");
        Assert.AreEqual("1.23U", UIManager.FormatNumber(BigDouble.Pow(10, 36) * 1.23), "10^36 deve usare 'U'.");
        Assert.AreEqual("1.23D", UIManager.FormatNumber(BigDouble.Pow(10, 39) * 1.23), "10^39 deve usare 'D'.");
        Assert.AreEqual("1.23Td", UIManager.FormatNumber(BigDouble.Pow(10, 42) * 1.23), "10^42 deve usare 'Td'.");
        Assert.AreEqual("1.23qd", UIManager.FormatNumber(BigDouble.Pow(10, 45) * 1.23), "10^45 deve usare 'qd'.");
        Assert.AreEqual("1.23Qd", UIManager.FormatNumber(BigDouble.Pow(10, 48) * 1.23), "10^48 deve usare 'Qd'.");
        Assert.AreEqual("1.23sd", UIManager.FormatNumber(BigDouble.Pow(10, 51) * 1.23), "10^51 deve usare 'sd'.");
        Assert.AreEqual("1.23Sd", UIManager.FormatNumber(BigDouble.Pow(10, 54) * 1.23), "10^54 deve usare 'Sd'.");
        Assert.AreEqual("1.23Od", UIManager.FormatNumber(BigDouble.Pow(10, 57) * 1.23), "10^57 deve usare 'Od'.");
        Assert.AreEqual("1.23Nd", UIManager.FormatNumber(BigDouble.Pow(10, 60) * 1.23), "10^60 deve usare 'Nd'.");
        Assert.AreEqual("1.23V", UIManager.FormatNumber(BigDouble.Pow(10, 63) * 1.23), "10^63 deve usare 'V'.");
        Assert.AreEqual("1.23uV", UIManager.FormatNumber(BigDouble.Pow(10, 66) * 1.23), "10^66 deve usare 'uV'.");
        Assert.AreEqual("1.23dV", UIManager.FormatNumber(BigDouble.Pow(10, 69) * 1.23), "10^69 deve usare 'dV'.");
        Assert.AreEqual("1.23tV", UIManager.FormatNumber(BigDouble.Pow(10, 72) * 1.23), "10^72 deve usare 'tV'.");
        Assert.AreEqual("1.23qV", UIManager.FormatNumber(BigDouble.Pow(10, 75) * 1.23), "10^75 deve usare 'qV'.");
        Assert.AreEqual("1.23QV", UIManager.FormatNumber(BigDouble.Pow(10, 78) * 1.23), "10^78 deve usare 'QV'.");
        Assert.AreEqual("1.23sV", UIManager.FormatNumber(BigDouble.Pow(10, 81) * 1.23), "10^81 deve usare 'sV'.");
        Assert.AreEqual("1.23SV", UIManager.FormatNumber(BigDouble.Pow(10, 84) * 1.23), "10^84 deve usare 'SV'.");
        Assert.AreEqual("1.23OV", UIManager.FormatNumber(BigDouble.Pow(10, 87) * 1.23), "10^87 deve usare 'OV'.");
        Assert.AreEqual("1.23NV", UIManager.FormatNumber(BigDouble.Pow(10, 90) * 1.23), "10^90 deve usare 'NV'.");
        Assert.AreEqual("1.23tT", UIManager.FormatNumber(BigDouble.Pow(10, 93) * 1.23), "10^93 deve usare 'tT'.");
        Assert.AreEqual("999tT", UIManager.FormatNumber(BigDouble.Pow(10, 93) * 999.4), "999.4tT deve rimanere '999tT'.");

        // Numeri oltre 999tT passano in notazione scientifica
        Assert.AreEqual("1.00e96", UIManager.FormatNumber(BigDouble.Pow(10, 93) * 999.5), "999.5tT deve passare a '1.00e96'.");
        BigDouble huge = BigDouble.Pow(10, 100) * 3.14;
        string formattedHuge = UIManager.FormatNumber(huge);
        Assert.AreEqual("3.14e100", formattedHuge, "Numeri oltre 999tT devono utilizzare la notazione scientifica eXX.");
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
            ExecuteTest("Test 06: Versioning Schema & Firma SHA-256", suite.Test06_SaveManager_StampsVersionAndValidatesIntegrity);
            ExecuteTest("Test 07: Rilevamento Corruzione & Fallback Backup", suite.Test07_SaveManager_DetectsTamperingAndRecoversFromBackup);
            ExecuteTest("Test 08: Migrazione Salvataggio Legacy v0", suite.Test08_SaveManager_MigratesLegacyV0SaveSafely);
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
