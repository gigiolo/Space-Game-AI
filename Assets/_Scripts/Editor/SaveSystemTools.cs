using UnityEngine;
using UnityEditor;
using System.IO;

public static class SaveSystemTools
{
    [MenuItem("Tools/Salvataggio/Apri Cartella Salvataggi")]
    public static void OpenSaveFolder()
    {
        string path = Application.persistentDataPath;
        if (!Directory.Exists(path))
        {
            Directory.CreateDirectory(path);
        }
        EditorUtility.RevealInFinder(path);
    }

    [MenuItem("Tools/Salvataggio/Verifica Stato File di Salvataggio")]
    public static void CheckSaveStatus()
    {
        string folder = Application.persistentDataPath;
        string main = Path.Combine(folder, "savegame.json");
        string bak = Path.Combine(folder, "savegame.json.bak");
        string tmp = Path.Combine(folder, "savegame.json.tmp");

        Debug.Log($"<color=cyan>[SaveSystemTools]</color> Cartella persistente: <b>{folder}</b>");

        if (File.Exists(main))
        {
            FileInfo fi = new FileInfo(main);
            Debug.Log($"<color=green>[SaveSystemTools]</color> <b>savegame.json</b> presente: {fi.Length} bytes, Ultima modifica: {fi.LastWriteTime}");
            try
            {
                string text = File.ReadAllText(main);
                SaveData data = JsonUtility.FromJson<SaveData>(text);
                if (data != null)
                {
                    string integrityStatus = SaveManager.CheckFileIntegrityStatus(main);
                    System.Text.StringBuilder sb = new System.Text.StringBuilder();
                    sb.AppendLine("<b>--- STATO DATI SALVATI (savegame.json) ---</b>");
                    sb.AppendLine($"• Versione Schema: <b>v{data.saveVersion}</b> (corrente: v{SaveData.CURRENT_SAVE_VERSION}) | Integrità SHA-256: <b>{integrityStatus}</b>");
                    sb.AppendLine($"• Prima Sessione: {data.isFirstSession} | Intro: {data.isIntroCompleted} | Tutorial: {data.isTutorialCompleted}");
                    sb.AppendLine($"• Emettitori salvati: <b>{data.emitterCount}</b>");
                    sb.AppendLine($"• Energia attuale: {data.currentEnergy} | Rendita storica: {data.lifetimeEarnings}");
                    sb.AppendLine($"• Livello Logistica: {data.logisticsLevel} | Temperatura: {data.currentTemperature:F2}");
                    sb.AppendLine($"• Nodi Scientifici: {data.scientificNodes} | Iridio Puro: {data.pureIridium} | Manipolatori: {data.quantumManipulators}");
                    sb.AppendLine($"• Indice Pianeta: {data.currentPlanetIndex} | In Viaggio: {data.isTraveling}");
                    sb.AppendLine($"• Luci Città salvate: {data.cityLightPositions?.Count ?? 0}");

                    int resCount = data.researches != null ? data.researches.Count : 0;
                    sb.AppendLine($"• Ricerche con livello > 0 ({resCount}):");
                    if (data.researches != null && data.researches.Count > 0)
                    {
                        foreach (var r in data.researches)
                        {
                            sb.AppendLine($"   - ID: <b>{r.id}</b> -> Livello: <b>{r.level}</b>");
                        }
                    }
                    else
                    {
                        sb.AppendLine("   <i>(Nessuna ricerca salvata con livello > 0)</i>");
                    }

                    int shipCount = data.spaceships != null ? data.spaceships.Count : 0;
                    sb.AppendLine($"• Navi flotta con livello > 0 ({shipCount}):");
                    if (data.spaceships != null && data.spaceships.Count > 0)
                    {
                        foreach (var s in data.spaceships)
                        {
                            sb.AppendLine($"   - ID: <b>{s.id}</b> -> Livello: <b>{s.level}</b>");
                        }
                    }

                    Debug.Log($"<color=white>[SaveSystemTools]</color>\n{sb.ToString()}");
                }
                else
                {
                    Debug.LogWarning("<color=yellow>[SaveSystemTools]</color> Deserializzazione fallita: JsonUtility ha restituito null.");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[SaveSystemTools] Errore lettura/deserializzazione savegame.json: {ex.Message}");
            }
        }
        else
        {
            Debug.LogWarning("<color=yellow>[SaveSystemTools]</color> <b>savegame.json</b> NON TROVATO.");
        }

        // Se siamo in Play Mode, mostriamo anche lo stato live in memoria del GameManager
        if (Application.isPlaying && GameManager.Instance != null)
        {
            var gm = GameManager.Instance;
            Debug.Log($"<color=cyan>[SaveSystemTools] STATO RUNTIME ATTIVO:</color>\n" +
                      $"• Emettitori: <b>{gm.EmitterCount}</b> / Cap: <b>{gm.EmitterCap}</b> (Bonus Ricerca Cap: +{gm.EmitterCapResearchBonus})\n" +
                      $"• Produzione Energetica/s: <b>{gm.EffectiveIncomePerSec}</b> (Moltiplicatore Ricerca: {gm.ResearchMultiplier}x)\n" +
                      $"• Energia Corrente: <b>{gm.CurrentEnergy}</b>\n" +
                      $"• Prima Sessione: {gm.IsFirstSession} | Tutorial Completato: {gm.IsTutorialCompleted}");
        }

        if (File.Exists(bak))
        {
            FileInfo fiBak = new FileInfo(bak);
            Debug.Log($"<color=orange>[SaveSystemTools]</color> <b>savegame.json.bak</b> (Backup) presente: {fiBak.Length} bytes, Ultima modifica: {fiBak.LastWriteTime}");
        }
        else
        {
            Debug.Log("<color=grey>[SaveSystemTools]</color> Nessun backup (savegame.json.bak) presente.");
        }

        if (File.Exists(tmp))
        {
            FileInfo fiTmp = new FileInfo(tmp);
            Debug.LogWarning($"<color=yellow>[SaveSystemTools]</color> Trovato file residuo temporaneo <b>savegame.json.tmp</b> ({fiTmp.Length} bytes).");
        }
    }

    [MenuItem("Tools/Salvataggio/Forza Salvataggio Ora", false, 100)]
    public static void ForceSave()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Salvataggio", "Devi essere in Play Mode (simulatore attivo) per salvare lo stato di gioco del GameManager.", "OK");
            return;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SaveGame();
            Debug.Log("<color=green>[SaveSystemTools]</color> Salvataggio forzato eseguito con successo!");
        }
        else
        {
            Debug.LogError("[SaveSystemTools] Impossibile salvare: GameManager.Instance è null.");
        }
    }

    [MenuItem("Tools/Salvataggio/Ricarica Salvataggio", false, 101)]
    public static void ForceLoad()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Salvataggio", "Devi essere in Play Mode per ricaricare il salvataggio nel GameManager.", "OK");
            return;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.LoadGame();
            Debug.Log("<color=green>[SaveSystemTools]</color> Ricaricamento eseguito con successo!");
        }
        else
        {
            Debug.LogError("[SaveSystemTools] Impossibile ricaricare: GameManager.Instance è null.");
        }
    }

    [MenuItem("Tools/Salvataggio/Cancella Salvataggio (Wipe)", false, 102)]
    public static void WipeSave()
    {
        bool confirm = EditorUtility.DisplayDialog("Conferma Cancellazione", "Sei sicuro di voler eliminare definitivamente savegame.json e tutti i suoi backup?", "Sì, Elimina", "Annulla");
        if (confirm)
        {
            SaveManager.DeleteSaveFile();
            Debug.Log("<color=red>[SaveSystemTools]</color> File di salvataggio eliminato.");
        }
    }
}
