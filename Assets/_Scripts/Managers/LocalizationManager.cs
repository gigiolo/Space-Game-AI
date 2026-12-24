// --- File: _Scripts/Managers/LocalizationManager.cs ---
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class LocalizationEntry
{
    public string key;
    public string value;
}

[Serializable]
public class LocalizationTable
{
    public List<LocalizationEntry> entries = new List<LocalizationEntry>();
}

/// <summary>
/// Sistema leggero di localizzazione IT/EN basato su file JSON in Resources/Localization/.
/// Non dipende da Addressables né da com.unity.localization e salva la preferenza in PlayerPrefs.
/// </summary>
public static class LocalizationManager
{
    public const string LanguagePrefKey = "Setting_Language";
    public const string ResourcesFolder = "Localization";
    public const string LangItalian = "it";
    public const string LangEnglish = "en";

    public static event Action<string> OnLanguageChanged;

    private static readonly Dictionary<string, string> _activeEntries =
        new Dictionary<string, string>(StringComparer.Ordinal);

    private static bool _initialized = false;
    private static string _currentLanguage = LangEnglish;

    public static string CurrentLanguage
    {
        get
        {
            EnsureInitialized();
            return _currentLanguage;
        }
    }

    public static bool IsItalian => CurrentLanguage == LangItalian;
    public static bool IsEnglish => CurrentLanguage == LangEnglish;
    public static int LoadedEntryCount
    {
        get
        {
            EnsureInitialized();
            return _activeEntries.Count;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        _initialized = false;
        _currentLanguage = LangEnglish;
        _activeEntries.Clear();
        OnLanguageChanged = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInitialize()
    {
        EnsureInitialized();
    }

    public static void EnsureInitialized()
    {
        if (_initialized) return;

        string saved = PlayerPrefs.GetString(LanguagePrefKey, string.Empty);
        if (string.IsNullOrEmpty(saved))
        {
            _currentLanguage = Application.systemLanguage == SystemLanguage.Italian
                ? LangItalian
                : LangEnglish;
        }
        else
        {
            _currentLanguage = NormalizeLanguageCode(saved);
        }

        LoadActiveTable();
        _initialized = true;
    }

    public static string NormalizeLanguageCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return LangEnglish;

        string normalized = code.Trim().ToLowerInvariant();
        if (normalized == LangItalian || normalized.StartsWith("it-") || normalized.StartsWith("it_"))
            return LangItalian;

        return LangEnglish;
    }

    public static void SetLanguage(string languageCode, bool savePreference = true)
    {
        EnsureInitialized();

        string target = NormalizeLanguageCode(languageCode);
        if (target == _currentLanguage && _activeEntries.Count > 0)
        {
            if (savePreference)
            {
                PlayerPrefs.SetString(LanguagePrefKey, _currentLanguage);
                PlayerPrefs.Save();
            }
            return;
        }

        _currentLanguage = target;

        if (savePreference)
        {
            PlayerPrefs.SetString(LanguagePrefKey, _currentLanguage);
            PlayerPrefs.Save();
        }

        LoadActiveTable();
        OnLanguageChanged?.Invoke(_currentLanguage);
    }

    public static void ToggleLanguage()
    {
        SetLanguage(IsItalian ? LangEnglish : LangItalian);
    }

    public static void Reload()
    {
        EnsureInitialized();
        LoadActiveTable();
        OnLanguageChanged?.Invoke(_currentLanguage);
    }

    public static bool HasKey(string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        EnsureInitialized();
        return _activeEntries.TryGetValue(key, out string value) && !string.IsNullOrEmpty(value);
    }

    public static string Get(string key, string fallback = null)
    {
        if (string.IsNullOrEmpty(key))
            return fallback ?? string.Empty;

        EnsureInitialized();

        if (_activeEntries.TryGetValue(key, out string value) && !string.IsNullOrEmpty(value))
            return value;

        return fallback ?? key;
    }

    public static string Format(string key, string fallback, params object[] args)
    {
        string template = Get(key, fallback);
        if (args == null || args.Length == 0) return template;

        try
        {
            return string.Format(template, args);
        }
        catch (FormatException ex)
        {
            Debug.LogWarning($"[LocalizationManager] Errore di formattazione per la chiave '{key}' ({_currentLanguage}): {ex.Message}");
            return template;
        }
    }

    private static void LoadActiveTable()
    {
        _activeEntries.Clear();

        string resourcePath = $"{ResourcesFolder}/{_currentLanguage}";
        TextAsset jsonAsset = Resources.Load<TextAsset>(resourcePath);
        if (jsonAsset == null)
        {
            Debug.LogWarning($"[LocalizationManager] File di lingua non trovato in Resources/{resourcePath}.json");
            return;
        }

        try
        {
            LocalizationTable table = JsonUtility.FromJson<LocalizationTable>(jsonAsset.text);
            if (table == null || table.entries == null)
            {
                Debug.LogWarning($"[LocalizationManager] Struttura JSON non valida in Resources/{resourcePath}.json");
                return;
            }

            for (int i = 0; i < table.entries.Count; i++)
            {
                LocalizationEntry entry = table.entries[i];
                if (entry == null || string.IsNullOrEmpty(entry.key)) continue;
                _activeEntries[entry.key] = entry.value ?? string.Empty;
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[LocalizationManager] Errore lettura Resources/{resourcePath}.json: {ex.Message}");
        }
    }

    // --- Helper deterministici per ScriptableObject (fallback sicuro ai campi italiani dell'asset) ---

    public static string BuildKey(string prefix, string rawId, string field)
    {
        string safeId = string.IsNullOrWhiteSpace(rawId) ? "unknown" : rawId.Trim();
        return $"{prefix}.{safeId}.{field}";
    }

    public static string ResearchTitle(ResearchDefinition def) =>
        def == null ? string.Empty : Get(BuildKey("research", def.id, "title"), def.title);

    public static string ResearchDescription(ResearchDefinition def) =>
        def == null ? string.Empty : Get(BuildKey("research", def.id, "desc"), def.description);

    public static string TheoryName(PhysicalTheorySO so) =>
        so == null ? string.Empty : Get(BuildKey("theory", so.id, "name"), so.theoryName);

    public static string TheoryLog(PhysicalTheorySO so) =>
        so == null ? string.Empty : Get(BuildKey("theory", so.id, "log"), so.discoveryLog);

    public static string StoryTitle(StoryChapterSO so) =>
        so == null ? string.Empty : Get(BuildKey("story", so.chapterId, "title"), so.chapterTitle);

    public static string StoryContent(StoryChapterSO so) =>
        so == null ? string.Empty : Get(BuildKey("story", so.chapterId, "content"), so.chapterContent);

    public static string SectorName(SectorTargetSO so) =>
        so == null ? string.Empty : Get(BuildKey("sector", so.id, "name"), so.targetName);

    public static string SectorDescription(SectorTargetSO so) =>
        so == null ? string.Empty : Get(BuildKey("sector", so.id, "desc"), so.description);

    public static string ConditionName(SectorConditionSO so) =>
        so == null ? string.Empty : Get(BuildKey("condition", so.conditionId, "name"), so.conditionName);

    public static string ConditionDescription(SectorConditionSO so) =>
        so == null ? string.Empty : Get(BuildKey("condition", so.conditionId, "desc"), so.telemetryDescription);

    public static string ProbeEventTitle(ProbeFlightEventSO so) =>
        so == null ? string.Empty : Get(BuildKey("probe_event", so.eventId, "title"), so.eventTitle);

    public static string ProbeEventDescription(ProbeFlightEventSO so) =>
        so == null ? string.Empty : Get(BuildKey("probe_event", so.eventId, "desc"), so.logDescription);

    public static string DroneMissionName(DroneMissionSO so) =>
        so == null ? string.Empty : Get(BuildKey("drone_mission", so.id, "name"), so.missionName);

    public static string DroneMissionDescription(DroneMissionSO so) =>
        so == null ? string.Empty : Get(BuildKey("drone_mission", so.id, "desc"), so.description);

    public static string SpaceshipTitle(SpaceshipDefinition def) =>
        def == null ? string.Empty : Get(BuildKey("spaceship", def.id, "title"), def.title);

    public static string SpaceshipDescription(SpaceshipDefinition def) =>
        def == null ? string.Empty : Get(BuildKey("spaceship", def.id, "desc"), def.description);

    public static string PlanetName(PlanetData data) =>
        data == null ? string.Empty : Get(BuildKey("planet", data.name, "name"), data.planetName);
}
