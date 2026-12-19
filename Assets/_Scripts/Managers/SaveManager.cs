using UnityEngine;
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

public static class SaveManager
{
    private static readonly string fileName = "savegame.json";
    private static readonly string tempFileName = "savegame.json.tmp";
    private static readonly string backupFileName = "savegame.json.bak";

    private const int MODULAR_STATION_SECTIONS = 8;

    public static string GetSavePath() => Path.Combine(Application.persistentDataPath, fileName);
    public static string GetBackupPath() => Path.Combine(Application.persistentDataPath, backupFileName);
    public static string GetTempPath() => Path.Combine(Application.persistentDataPath, tempFileName);

    public static bool SaveFileExists()
    {
        string main = GetSavePath();
        if (File.Exists(main) && new FileInfo(main).Length > 0) return true;
        string tmp = GetTempPath();
        if (File.Exists(tmp) && new FileInfo(tmp).Length > 0) return true;
        string bak = GetBackupPath();
        if (File.Exists(bak) && new FileInfo(bak).Length > 0) return true;
        return false;
    }

    /// <summary>
    /// Calcola un digest SHA-256 deterministico sui dati serializzati (con integrityHash escluso).
    /// Serve a rilevare corruzione silenziosa, troncamento o manomissione del file di salvataggio.
    /// </summary>
    public static string ComputeIntegrityHash(SaveData data)
    {
        if (data == null) return "";

        string previousHash = data.integrityHash;
        try
        {
            data.integrityHash = "";
            string canonicalJson = JsonUtility.ToJson(data, false);
            byte[] bytes = Encoding.UTF8.GetBytes(canonicalJson);
            using (SHA256 sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(bytes);
                StringBuilder sb = new StringBuilder(digest.Length * 2);
                for (int i = 0; i < digest.Length; i++)
                {
                    sb.Append(digest[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }
        finally
        {
            data.integrityHash = previousHash;
        }
    }

    /// <summary>
    /// Verifica lo stato di integrità di un file di salvataggio su disco.
    /// Restituisce "VALIDO", "LEGACY" (pre-v2 senza hash), "CORROTTO" o "NON_TROVATO".
    /// </summary>
    public static string CheckFileIntegrityStatus(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "NON_TROVATO";
        try
        {
            if (new FileInfo(path).Length <= 0) return "CORROTTO";
            string json = File.ReadAllText(path);
            SaveData data = JsonUtility.FromJson<SaveData>(json);
            if (data == null) return "CORROTTO";

            if (string.IsNullOrEmpty(data.integrityHash))
            {
                return data.saveVersion >= 2 ? "CORROTTO" : "LEGACY";
            }

            string expected = ComputeIntegrityHash(data);
            return string.Equals(data.integrityHash, expected, StringComparison.OrdinalIgnoreCase)
                ? "VALIDO"
                : "CORROTTO";
        }
        catch
        {
            return "CORROTTO";
        }
    }

    /// <summary>
    /// Applica le migrazioni di schema in sequenza per portare salvataggi precedenti
    /// alla versione corrente (SaveData.CURRENT_SAVE_VERSION).
    /// Non modifica né declassa salvataggi provenienti da versioni future.
    /// </summary>
    public static bool MigrateIfNeeded(SaveData data)
    {
        if (data == null) return false;

        int startVersion = data.saveVersion;
        if (startVersion > SaveData.CURRENT_SAVE_VERSION)
        {
            Debug.LogWarning($"<color=yellow>[SaveManager]</color> Salvataggio di versione futura (v{startVersion} > v{SaveData.CURRENT_SAVE_VERSION}). Caricato senza downgrade.");
            return false;
        }

        if (startVersion == SaveData.CURRENT_SAVE_VERSION)
        {
            return false;
        }

        // --- v0 -> v1: normalizzazione collezioni e indici base ---
        if (data.saveVersion < 1)
        {
            if (data.researches == null) data.researches = new List<ResearchSaveData>();
            if (data.spaceships == null) data.spaceships = new List<ResearchSaveData>();
            if (data.cityLightPositions == null) data.cityLightPositions = new List<string>();
            if (data.discoveredTheories == null) data.discoveredTheories = new List<TheorySaveData>();
            if (data.activeTheories == null) data.activeTheories = new List<string>();
            if (data.activeDrones == null) data.activeDrones = new List<DroneSaveData>();
            if (data.sectorProgresses == null) data.sectorProgresses = new List<SectorProgressSaveData>();
            if (data.purchasedStationPieces == null) data.purchasedStationPieces = new List<string>();
            if (data.activeStationConstructions == null) data.activeStationConstructions = new List<StationConstructionSaveData>();
            if (data.completedObjectiveIds == null) data.completedObjectiveIds = new List<string>();
            if (data.claimedObjectiveIds == null) data.claimedObjectiveIds = new List<string>();

            if (data.modularStationSectionLevels == null)
            {
                data.modularStationSectionLevels = new int[MODULAR_STATION_SECTIONS];
            }
            else if (data.modularStationSectionLevels.Length < MODULAR_STATION_SECTIONS)
            {
                int[] resized = new int[MODULAR_STATION_SECTIONS];
                Array.Copy(data.modularStationSectionLevels, resized, data.modularStationSectionLevels.Length);
                data.modularStationSectionLevels = resized;
            }

            if (data.currentPlanetIndex < 0) data.currentPlanetIndex = 0;
            data.saveVersion = 1;
        }

        // --- v1 -> v2: normalizzazione valute BigDouble e termodinamica (modello premium) ---
        if (data.saveVersion < 2)
        {
            if (string.IsNullOrEmpty(data.currentEnergy)) data.currentEnergy = "0";
            if (string.IsNullOrEmpty(data.lifetimeEarnings)) data.lifetimeEarnings = "0";
            if (string.IsNullOrEmpty(data.totalLifetimeEarnings)) data.totalLifetimeEarnings = data.lifetimeEarnings;
            if (string.IsNullOrEmpty(data.scientificNodes)) data.scientificNodes = "0";
            if (string.IsNullOrEmpty(data.pureIridium)) data.pureIridium = "0";
            if (string.IsNullOrEmpty(data.quantumManipulators)) data.quantumManipulators = "0";
            if (data.currentTemperature < 0f) data.currentTemperature = 0f;
            data.saveVersion = 2;
        }

        Debug.Log($"<color=cyan>[SaveManager]</color> Salvataggio migrato da v{startVersion} a v{data.saveVersion}.");
        return true;
    }

    public static void Save(SaveData data)
    {
        if (data == null)
        {
            Debug.LogError("<color=red>[SaveManager]</color> Tentativo di salvare un oggetto SaveData nullo!");
            return;
        }

        try
        {
            // Imposta versione corrente e firma SHA-256 prima di serializzare
            data.saveVersion = SaveData.CURRENT_SAVE_VERSION;
            data.integrityHash = ComputeIntegrityHash(data);

            string json = JsonUtility.ToJson(data, true);
            if (string.IsNullOrEmpty(json))
            {
                Debug.LogError("<color=red>[SaveManager]</color> JsonUtility ha prodotto un JSON vuoto!");
                return;
            }

            string mainPath = Path.Combine(Application.persistentDataPath, fileName);
            string tmpPath = Path.Combine(Application.persistentDataPath, tempFileName);
            string bakPath = Path.Combine(Application.persistentDataPath, backupFileName);

            string dir = Path.GetDirectoryName(mainPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            // 1. Scrittura sicura sul file temporaneo
            File.WriteAllText(tmpPath, json);

            // 2. Se il salvataggio principale esiste già ed è valido, lo archiviamo come backup
            if (File.Exists(mainPath))
            {
                try
                {
                    FileInfo fiMain = new FileInfo(mainPath);
                    if (fiMain.Length > 0)
                    {
                        File.Copy(mainPath, bakPath, true);
                    }
                }
                catch (Exception exBak)
                {
                    Debug.LogWarning($"<color=yellow>[SaveManager]</color> Impossibile aggiornare il backup: {exBak.Message}");
                }
            }

            // 3. Sovrascrittura sicura con overwrite: evita l'errore NTFS delete-pending di File.Delete + File.Move
            File.Copy(tmpPath, mainPath, true);

            // 4. Pulizia del file temporaneo
            try
            {
                if (File.Exists(tmpPath))
                {
                    File.Delete(tmpPath);
                }
            }
            catch {}

            long bytes = new FileInfo(mainPath).Length;
            Debug.Log($"<color=cyan>[SaveManager]</color> Gioco salvato con successo (v{data.saveVersion}, {bytes} bytes) in: {mainPath}");
        }
        catch (Exception e)
        {
            Debug.LogError($"<color=red>[SaveManager]</color> Errore critico durante il salvataggio: {e.Message}\n{e.StackTrace}");
        }
    }

    private static bool TryLoadAndValidate(string path, string label, out SaveData data, out long bytes)
    {
        data = null;
        bytes = 0;

        if (!File.Exists(path)) return false;

        try
        {
            FileInfo fi = new FileInfo(path);
            if (fi.Length <= 0)
            {
                Debug.LogWarning($"<color=yellow>[SaveManager]</color> File '{label}' vuoto (0 bytes).");
                return false;
            }

            bytes = fi.Length;
            string json = File.ReadAllText(path);
            SaveData parsed = JsonUtility.FromJson<SaveData>(json);
            if (parsed == null)
            {
                Debug.LogWarning($"<color=yellow>[SaveManager]</color> Deserializzazione nulla per '{label}'.");
                return false;
            }

            // Verifica integrità SHA-256
            if (!string.IsNullOrEmpty(parsed.integrityHash))
            {
                string expectedHash = ComputeIntegrityHash(parsed);
                if (!string.Equals(parsed.integrityHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogError($"<color=red>[SaveManager]</color> Integrità compromessa per '{label}' (hash SHA-256 non valido). Tentativo di recupero...");
                    return false;
                }
            }
            else if (parsed.saveVersion >= 2)
            {
                Debug.LogError($"<color=red>[SaveManager]</color> Hash di integrità mancante su salvataggio v{parsed.saveVersion} in '{label}'. Tentativo di recupero...");
                return false;
            }

            MigrateIfNeeded(parsed);
            data = parsed;
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"<color=red>[SaveManager]</color> Errore lettura file '{label}': {e.Message}. Tentativo di recupero...");
            return false;
        }
    }

    public static SaveData Load()
    {
        string mainPath = Path.Combine(Application.persistentDataPath, fileName);
        string tmpPath = Path.Combine(Application.persistentDataPath, tempFileName);
        string bakPath = Path.Combine(Application.persistentDataPath, backupFileName);

        // 1. Tentativo di caricamento dal file principale
        if (TryLoadAndValidate(mainPath, fileName, out SaveData mainData, out long mainBytes))
        {
            Debug.Log($"<color=green>[SaveManager]</color> Salvataggio caricato con successo (v{mainData.saveVersion}, {mainBytes} bytes) da: {mainPath}");
            return mainData;
        }

        // 2. Fallback intermedio: recupero dal file temporaneo (.tmp)
        if (TryLoadAndValidate(tmpPath, tempFileName, out SaveData tmpData, out long tmpBytes))
        {
            Debug.LogWarning($"<color=orange>[SaveManager]</color> RECUPERO RIUSCITO dal file temporaneo '{tempFileName}' (v{tmpData.saveVersion}, {tmpBytes} bytes)!");
            try { File.Copy(tmpPath, mainPath, true); } catch {}
            return tmpData;
        }

        // 3. Fallback: recupero dal file di Backup (.bak)
        if (TryLoadAndValidate(bakPath, backupFileName, out SaveData bakData, out long bakBytes))
        {
            Debug.LogWarning($"<color=orange>[SaveManager]</color> RECUPERO RIUSCITO dal file di backup '{backupFileName}' (v{bakData.saveVersion}, {bakBytes} bytes)!");
            try { File.Copy(bakPath, mainPath, true); } catch {}
            return bakData;
        }

        // 4. Nessun salvataggio trovato
        Debug.Log("<color=grey>[SaveManager]</color> Nessun file di salvataggio valido trovato (nuova partita o reset).");
        return null;
    }

    public static void DeleteSaveFile()
    {
        string mainPath = Path.Combine(Application.persistentDataPath, fileName);
        string tmpPath = Path.Combine(Application.persistentDataPath, tempFileName);
        string bakPath = Path.Combine(Application.persistentDataPath, backupFileName);

        bool deletedAny = false;

        if (File.Exists(mainPath)) { try { File.Delete(mainPath); deletedAny = true; } catch {} }
        if (File.Exists(tmpPath))  { try { File.Delete(tmpPath);  deletedAny = true; } catch {} }
        if (File.Exists(bakPath))  { try { File.Delete(bakPath);  deletedAny = true; } catch {} }

        if (deletedAny)
            Debug.Log("<color=yellow>[SaveManager]</color> File di salvataggio e copie di backup eliminati con successo.");
        else
            Debug.Log("<color=grey>[SaveManager]</color> Nessun file di salvataggio trovato da eliminare.");
    }
}
