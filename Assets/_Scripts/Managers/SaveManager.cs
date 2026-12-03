using UnityEngine;
using System.IO; 

public static class SaveManager
{
    private static readonly string fileName = "savegame.json";
    private static readonly string tempFileName = "savegame.json.tmp";
    private static readonly string backupFileName = "savegame.json.bak";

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

    public static void Save(SaveData data)
    {
        if (data == null)
        {
            Debug.LogError("<color=red>[SaveManager]</color> Tentativo di salvare un oggetto SaveData nullo!");
            return;
        }

        try
        {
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
                catch (System.Exception exBak)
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
            Debug.Log($"<color=cyan>[SaveManager]</color> Gioco salvato con successo ({bytes} bytes) in: {mainPath}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"<color=red>[SaveManager]</color> Errore critico durante il salvataggio: {e.Message}\n{e.StackTrace}");
        }
    }

    public static SaveData Load()
    {
        string mainPath = Path.Combine(Application.persistentDataPath, fileName);
        string tmpPath = Path.Combine(Application.persistentDataPath, tempFileName);
        string bakPath = Path.Combine(Application.persistentDataPath, backupFileName);

        // 1. Tentativo di caricamento dal file principale
        if (File.Exists(mainPath))
        {
            try
            {
                FileInfo fi = new FileInfo(mainPath);
                if (fi.Length > 0)
                {
                    string json = File.ReadAllText(mainPath);
                    SaveData data = JsonUtility.FromJson<SaveData>(json);
                    if (data != null)
                    {
                        Debug.Log($"<color=green>[SaveManager]</color> Salvataggio caricato con successo ({fi.Length} bytes) da: {mainPath}");
                        return data;
                    }
                }
                Debug.LogWarning($"<color=yellow>[SaveManager]</color> File principale '{fileName}' vuoto (0 bytes) o deserializzazione nulla.");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"<color=red>[SaveManager]</color> Errore lettura file principale '{fileName}': {e.Message}. Tentativo da recupero...");
            }
        }

        // 2. Fallback intermedio: Tentativo di recupero dal file temporaneo (.tmp) se mainPath era mancante o corrotto
        if (File.Exists(tmpPath))
        {
            try
            {
                FileInfo fiTmp = new FileInfo(tmpPath);
                if (fiTmp.Length > 0)
                {
                    string jsonTmp = File.ReadAllText(tmpPath);
                    SaveData dataTmp = JsonUtility.FromJson<SaveData>(jsonTmp);
                    if (dataTmp != null)
                    {
                        Debug.LogWarning($"<color=orange>[SaveManager]</color> RECUPERO RIUSCITO dal file temporaneo '{tempFileName}' ({fiTmp.Length} bytes)!");
                        try { File.Copy(tmpPath, mainPath, true); } catch {}
                        return dataTmp;
                    }
                }
            }
            catch (System.Exception eTmp)
            {
                Debug.LogError($"<color=red>[SaveManager]</color> Errore lettura file temporaneo '{tempFileName}': {eTmp.Message}");
            }
        }

        // 3. Fallback: Tentativo di recupero dal file di Backup (.bak)
        if (File.Exists(bakPath))
        {
            try
            {
                FileInfo fiBak = new FileInfo(bakPath);
                if (fiBak.Length > 0)
                {
                    string jsonBak = File.ReadAllText(bakPath);
                    SaveData dataBak = JsonUtility.FromJson<SaveData>(jsonBak);
                    if (dataBak != null)
                    {
                        Debug.LogWarning($"<color=orange>[SaveManager]</color> RECUPERO RIUSCITO dal file di backup '{backupFileName}' ({fiBak.Length} bytes)!");
                        // Ripristiniamo anche il file principale per i futuri avvii
                        try
                        {
                            File.Copy(bakPath, mainPath, true);
                        }
                        catch {}
                        return dataBak;
                    }
                }
            }
            catch (System.Exception eBak)
            {
                Debug.LogError($"<color=red>[SaveManager]</color> Anche il file di backup è illeggibile: {eBak.Message}");
            }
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
