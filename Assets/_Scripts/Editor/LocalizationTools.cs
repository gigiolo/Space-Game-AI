// --- File: _Scripts/Editor/LocalizationTools.cs ---
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class LocalizationTools
{
    private const string LocalizationDir = "Assets/Resources/Localization";
    private const string ItJsonPath = LocalizationDir + "/it.json";
    private const string EnJsonPath = LocalizationDir + "/en.json";
    private const int MaxAuditSamples = 25;

    private static readonly Regex PlaceholderRegex = new Regex(@"\{\d+(?:[:,][^}]*)?\}", RegexOptions.Compiled);

    [MenuItem("Tools/Localizzazione/Estrai Chiavi da ScriptableObject (Aggiorna it.json)")]
    public static void ExtractKeysFromScriptableObjects()
    {
        EnsureDirectory();

        Dictionary<string, string> itMap = LoadDictionary(ItJsonPath);
        Dictionary<string, string> enMap = LoadDictionary(EnJsonPath);

        int itAdded = 0;
        int itFilled = 0;
        int itKeptExisting = 0;
        int enAddedStubs = 0;
        int assetsScanned = 0;

        void RegisterEntry(string key, string italianValue)
        {
            if (string.IsNullOrEmpty(key) || string.IsNullOrWhiteSpace(italianValue))
                return;

            if (!itMap.TryGetValue(key, out string existing))
            {
                itMap[key] = italianValue;
                itAdded++;
            }
            else if (string.IsNullOrEmpty(existing))
            {
                itMap[key] = italianValue;
                itFilled++;
            }
            else
            {
                itKeptExisting++;
            }

            if (!enMap.ContainsKey(key))
            {
                enMap[key] = string.Empty;
                enAddedStubs++;
            }
        }

        // 1. Ricerche
        foreach (var so in LoadAssetsOfType<ResearchDefinition>("Assets/Resources/ResearchData"))
        {
            assetsScanned++;
            RegisterEntry(LocalizationManager.BuildKey("research", so.id, "title"), so.title);
            RegisterEntry(LocalizationManager.BuildKey("research", so.id, "desc"), so.description);
        }

        // 2. Teorie Fisiche
        foreach (var so in LoadAssetsOfType<PhysicalTheorySO>("Assets/Resources/Physical_Theory"))
        {
            assetsScanned++;
            RegisterEntry(LocalizationManager.BuildKey("theory", so.id, "name"), so.theoryName);
            RegisterEntry(LocalizationManager.BuildKey("theory", so.id, "log"), so.discoveryLog);
        }

        // 3. Capitoli Storia
        foreach (var so in LoadAssetsOfType<StoryChapterSO>("Assets/Resources/Story_chapters"))
        {
            assetsScanned++;
            RegisterEntry(LocalizationManager.BuildKey("story", so.chapterId, "title"), so.chapterTitle);
            RegisterEntry(LocalizationManager.BuildKey("story", so.chapterId, "content"), so.chapterContent);
        }

        // 4. Settori
        foreach (var so in LoadAssetsOfType<SectorTargetSO>("Assets/Resources/Sectors"))
        {
            assetsScanned++;
            RegisterEntry(LocalizationManager.BuildKey("sector", so.id, "name"), so.targetName);
            RegisterEntry(LocalizationManager.BuildKey("sector", so.id, "desc"), so.description);
        }

        // 5. Condizioni Settore
        foreach (var so in LoadAssetsOfType<SectorConditionSO>("Assets/Resources/SectorConditions"))
        {
            assetsScanned++;
            RegisterEntry(LocalizationManager.BuildKey("condition", so.conditionId, "name"), so.conditionName);
            RegisterEntry(LocalizationManager.BuildKey("condition", so.conditionId, "desc"), so.telemetryDescription);
        }

        // 6. Eventi Sonda
        foreach (var so in LoadAssetsOfType<ProbeFlightEventSO>("Assets/Resources/ProbeFlightEvents"))
        {
            assetsScanned++;
            RegisterEntry(LocalizationManager.BuildKey("probe_event", so.eventId, "title"), so.eventTitle);
            RegisterEntry(LocalizationManager.BuildKey("probe_event", so.eventId, "desc"), so.logDescription);
        }

        // 7. Missioni Drone
        foreach (var so in LoadAssetsOfType<DroneMissionSO>("Assets/Resources/DroneMissions"))
        {
            assetsScanned++;
            RegisterEntry(LocalizationManager.BuildKey("drone_mission", so.id, "name"), so.missionName);
            RegisterEntry(LocalizationManager.BuildKey("drone_mission", so.id, "desc"), so.description);
        }

        // 8. Navi Spaziali
        foreach (var so in LoadAssetsOfType<SpaceshipDefinition>("Assets/Resources/Spaceships"))
        {
            assetsScanned++;
            RegisterEntry(LocalizationManager.BuildKey("spaceship", so.id, "title"), so.title);
            RegisterEntry(LocalizationManager.BuildKey("spaceship", so.id, "desc"), so.description);
        }

        // 9. Pianeti
        foreach (var so in LoadAssetsOfType<PlanetData>("Assets/Resources/Planets"))
        {
            assetsScanned++;
            RegisterEntry(LocalizationManager.BuildKey("planet", so.name, "name"), so.planetName);
        }

        SaveDictionary(ItJsonPath, itMap);
        SaveDictionary(EnJsonPath, enMap);

        AssetDatabase.Refresh();
        if (Application.isPlaying)
        {
            LocalizationManager.Reload();
        }

        Debug.Log(
            $"<color=cyan>[LocalizationTools]</color> Estrazione completata.\n" +
            $"• Asset scansionati: <b>{assetsScanned}</b>\n" +
            $"• it.json -> nuove: <b>{itAdded}</b>, riempite: <b>{itFilled}</b>, invariate: <b>{itKeptExisting}</b>, totale: <b>{itMap.Count}</b>\n" +
            $"• en.json -> nuovi stub aggiunti: <b>{enAddedStubs}</b>, totale: <b>{enMap.Count}</b>");
    }

    [MenuItem("Tools/Localizzazione/Verifica Chiavi Mancanti (Audit IT vs EN)")]
    public static void AuditMissingKeys()
    {
        Dictionary<string, string> itMap = LoadDictionary(ItJsonPath);
        Dictionary<string, string> enMap = LoadDictionary(EnJsonPath);

        List<string> missingInEn = new List<string>();
        List<string> emptyInEn = new List<string>();
        List<string> emptyInIt = new List<string>();
        List<string> placeholderMismatches = new List<string>();
        List<string> orphanInEn = new List<string>();

        foreach (var kv in itMap.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (string.IsNullOrEmpty(kv.Value))
                emptyInIt.Add(kv.Key);

            if (!enMap.TryGetValue(kv.Key, out string enValue))
            {
                missingInEn.Add(kv.Key);
            }
            else if (string.IsNullOrEmpty(enValue))
            {
                emptyInEn.Add(kv.Key);
            }
            else
            {
                string itPh = ExtractPlaceholdersSignature(kv.Value);
                string enPh = ExtractPlaceholdersSignature(enValue);
                if (itPh != enPh)
                {
                    placeholderMismatches.Add($"{kv.Key} (IT: [{itPh}] vs EN: [{enPh}])");
                }
            }
        }

        foreach (var kv in enMap.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (!itMap.ContainsKey(kv.Key))
                orphanInEn.Add(kv.Key);
        }

        int translatedEn = itMap.Count - missingInEn.Count - emptyInEn.Count;
        float coverage = itMap.Count > 0 ? (translatedEn * 100f / itMap.Count) : 0f;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"<color=cyan>[LocalizationTools]</color> <b>Audit IT vs EN</b>");
        sb.AppendLine($"• Chiavi totali IT: <b>{itMap.Count}</b> | Chiavi totali EN: <b>{enMap.Count}</b>");
        sb.AppendLine($"• Copertura EN tradotta: <b>{translatedEn}/{itMap.Count} ({coverage:F1}%)</b>");
        sb.AppendLine($"• Mancanti in EN: <b>{missingInEn.Count}</b> | Vuote in EN: <b>{emptyInEn.Count}</b> | Vuote in IT: <b>{emptyInIt.Count}</b>");
        sb.AppendLine($"• Orfane in EN (assenti in IT): <b>{orphanInEn.Count}</b> | Placeholder discordanti: <b>{placeholderMismatches.Count}</b>");

        AppendSampleList(sb, "Mancanti in EN", missingInEn);
        AppendSampleList(sb, "Vuote in EN", emptyInEn);
        AppendSampleList(sb, "Placeholder discordanti", placeholderMismatches);
        AppendSampleList(sb, "Orfane in EN", orphanInEn);

        if (missingInEn.Count == 0 && emptyInEn.Count == 0 && placeholderMismatches.Count == 0 && emptyInIt.Count == 0)
            Debug.Log(sb.ToString());
        else
            Debug.LogWarning(sb.ToString());
    }

    [MenuItem("Tools/Localizzazione/Apri Cartella Localization")]
    public static void OpenLocalizationFolder()
    {
        EnsureDirectory();
        EditorUtility.RevealInFinder(Path.GetFullPath(LocalizationDir));
    }

    private static List<T> LoadAssetsOfType<T>(string folder) where T : ScriptableObject
    {
        List<T> result = new List<T>();
        if (!AssetDatabase.IsValidFolder(folder))
            return result;

        string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                result.Add(asset);
        }

        return result;
    }

    private static void EnsureDirectory()
    {
        if (!Directory.Exists(LocalizationDir))
        {
            Directory.CreateDirectory(LocalizationDir);
        }
    }

    private static Dictionary<string, string> LoadDictionary(string path)
    {
        Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!File.Exists(path)) return map;

        try
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            LocalizationTable table = JsonUtility.FromJson<LocalizationTable>(json);
            if (table != null && table.entries != null)
            {
                for (int i = 0; i < table.entries.Count; i++)
                {
                    LocalizationEntry entry = table.entries[i];
                    if (entry == null || string.IsNullOrEmpty(entry.key)) continue;
                    map[entry.key] = entry.value ?? string.Empty;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[LocalizationTools] Impossibile leggere '{path}': {ex.Message}");
        }

        return map;
    }

    private static void SaveDictionary(string path, Dictionary<string, string> map)
    {
        LocalizationTable table = new LocalizationTable
        {
            entries = map
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new LocalizationEntry { key = kv.Key, value = kv.Value ?? string.Empty })
                .ToList()
        };

        string json = JsonUtility.ToJson(table, true);
        File.WriteAllText(path, json + Environment.NewLine, new UTF8Encoding(false));
    }

    private static string ExtractPlaceholdersSignature(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var matches = PlaceholderRegex.Matches(text);
        if (matches.Count == 0) return string.Empty;

        HashSet<string> tokens = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < matches.Count; i++)
        {
            tokens.Add(matches[i].Value);
        }
        return string.Join(",", tokens.OrderBy(t => t, StringComparer.Ordinal));
    }

    private static void AppendSampleList(StringBuilder sb, string label, List<string> items)
    {
        if (items.Count == 0) return;

        sb.AppendLine($"<b>{label}:</b>");
        int count = Math.Min(items.Count, MaxAuditSamples);
        for (int i = 0; i < count; i++)
        {
            sb.AppendLine($"  - {items[i]}");
        }
        if (items.Count > MaxAuditSamples)
        {
            sb.AppendLine($"  ... (+{items.Count - MaxAuditSamples} altre)");
        }
    }
}
