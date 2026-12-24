// --- File: _Scripts\Managers\OrbitalStationManager.cs ---
using System;
using System.Collections.Generic;
using UnityEngine;
using BreakInfinity;

public enum StationPieceCategory
{
    OrbitalRing,
    ProbeDock,
    StationEngines,
    StationModule
}

public enum StationPieceCurrency
{
    Energy,
    PureIridium
}

[System.Serializable]
public class RingStageConfig
{
    public string stageTitle;
    public string stageDescription;
    public StationPieceCurrency currency;
    public BigDouble cost;
    public string iconName;
    public float constructionTimeSeconds;

    public RingStageConfig(string title, string desc, StationPieceCurrency curr, BigDouble c, string icon, float timeSec = 10f)
    {
        stageTitle = title;
        stageDescription = desc;
        currency = curr;
        cost = c;
        iconName = icon;
        constructionTimeSeconds = timeSec;
    }
}

[System.Serializable]
public class StationConstructionJob
{
    public string pieceId;
    public int targetLevel;
    public long startTimestampUTC;
    public float durationSeconds;

    [System.NonSerialized]
    public long startTimestampMsUTC;

    public float GetElapsedSeconds()
    {
        if (startTimestampMsUTC > 0)
        {
            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            return Mathf.Max(0f, (float)((nowMs - startTimestampMsUTC) / 1000.0));
        }

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return Mathf.Max(0f, (float)(now - startTimestampUTC));
    }

    public float GetRemainingSeconds()
    {
        return Mathf.Max(0f, durationSeconds - GetElapsedSeconds());
    }

    public float GetProgressNormalized()
    {
        if (durationSeconds <= 0f) return 1f;
        return Mathf.Clamp01(GetElapsedSeconds() / durationSeconds);
    }

    public bool IsCompleted => GetRemainingSeconds() <= 0f;
}

[System.Serializable]
public class StationPieceItem
{
    public string id;
    public string title;
    [TextArea(2, 4)]
    public string description;
    public StationPieceCategory category;
    public StationPieceCurrency currency;
    public BigDouble baseCost;
    public float costMultiplier = 2.0f;
    public int currentLevel = 0;
    public int maxLevel = 1;
    public int ringStageIndex = -1; // 0..7 per segmenti anello (legacy), -1 per moduli
    public string prerequisiteId = "";
    public string iconName = "saturn";

    [Header("Tempi di Costruzione")]
    public float baseConstructionTime = 10f;
    public float timeMultiplier = 1.0f;

    // Configurazioni per i singoli stadi progressivi (usato per l'anello orbitale che ha costi e descrizioni per stadio)
    public List<RingStageConfig> stageConfigs = new List<RingStageConfig>();

    public float GetConstructionTime()
    {
        if (IsMaxed()) return 0f;

        if (OrbitalStationManager.TryGetUnifiedConstructionTime(currentLevel, out float unifiedSeconds))
        {
            return unifiedSeconds;
        }

        if (stageConfigs != null && stageConfigs.Count > 0)
        {
            if (currentLevel < stageConfigs.Count)
                return stageConfigs[currentLevel].constructionTimeSeconds;
            return 10f;
        }

        if (timeMultiplier <= 1f)
            return currentLevel == 0 ? baseConstructionTime : 10f;
        if (currentLevel == 0) return baseConstructionTime;
        return baseConstructionTime * Mathf.Pow(timeMultiplier, currentLevel);
    }

    public string GetFormattedConstructionTime()
    {
        float sec = GetConstructionTime();
        TimeSpan span = TimeSpan.FromSeconds(sec);
        if (span.TotalHours >= 1)
            return $"{(int)span.TotalHours:D2}:{span.Minutes:D2}:{span.Seconds:D2}";
        return $"{span.Minutes:D2}:{span.Seconds:D2}";
    }

    public BigDouble GetCost()
    {
        if (IsMaxed()) return 0;
        if (stageConfigs != null && stageConfigs.Count > 0)
        {
            if (currentLevel < stageConfigs.Count)
                return stageConfigs[currentLevel].cost;
            return 0;
        }

        if (costMultiplier <= 1f || currentLevel == 0) return baseCost;
        return baseCost * BigDouble.Pow(costMultiplier, currentLevel);
    }

    public StationPieceCurrency GetCurrency()
    {
        if (stageConfigs != null && stageConfigs.Count > 0)
        {
            if (currentLevel < stageConfigs.Count)
                return stageConfigs[currentLevel].currency;
        }
        return currency;
    }

    public string GetCurrentDescription()
    {
        if (stageConfigs != null && stageConfigs.Count > 0)
        {
            if (currentLevel < stageConfigs.Count)
                return stageConfigs[currentLevel].stageDescription;
            return description; // Testo a megastruttura completata (360°)
        }
        return description;
    }

    public string GetCurrentIconName()
    {
        if (stageConfigs != null && stageConfigs.Count > 0)
        {
            if (currentLevel < stageConfigs.Count && !string.IsNullOrEmpty(stageConfigs[currentLevel].iconName))
                return stageConfigs[currentLevel].iconName;
        }
        return iconName;
    }

    public bool IsMaxed() => currentLevel >= maxLevel;

    public bool IsUnlocked(OrbitalStationManager manager)
    {
        if (string.IsNullOrEmpty(prerequisiteId)) return true;
        if (manager == null) return true;
        var prereq = manager.GetPiece(prerequisiteId);
        return prereq != null && prereq.currentLevel > 0;
    }

    public string GetPrerequisiteTitle(OrbitalStationManager manager)
    {
        if (string.IsNullOrEmpty(prerequisiteId) || manager == null) return "";
        var prereq = manager.GetPiece(prerequisiteId);
        return prereq != null ? prereq.title : prerequisiteId;
    }
}

/// <summary>
/// Manager centrale per l'acquisto attivo e il controllo dei pezzi della Stazione Spaziale
/// e dei segmenti dell'Anello Orbitale Planetario.
/// Sostituisce il vecchio sblocco passivo legato alle ricerche con un sistema di acquisto attivo
/// con valute differenziate (Energia o Iridio Puro).
/// </summary>
public class OrbitalStationManager : MonoBehaviour
{
    public static OrbitalStationManager ActiveInstance => _instance;

    public static OrbitalStationManager Instance
    {
        get
        {
            if (_instance != null) return _instance;
            if (_isApplicationQuitting) return null;
            _instance = FindFirstObjectByType<OrbitalStationManager>();
            if (_instance == null)
            {
                GameObject go = new GameObject("OrbitalStationManager");
                _instance = go.AddComponent<OrbitalStationManager>();
                if (Application.isPlaying) DontDestroyOnLoad(go);
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static OrbitalStationManager _instance;
    private static bool _isApplicationQuitting = false;

    [Header("Catalogo Pezzi Stazione & Anello")]
    public List<StationPieceItem> allPieces = new List<StationPieceItem>();

    [Header("Profilo Dimensioni Standard Sfere 3D")]
    [Tooltip("Profilo condiviso per raggi e densità per livello di Condensatore, Magazzino Iridio e Astrolabio (se vuoto carica Resources/OrbitalSphereScaleProfile).")]
    [SerializeField] private OrbitalSphereScaleProfile sphereScaleProfile;
    public OrbitalSphereScaleProfile SphereScaleProfile => sphereScaleProfile;

    [Header("Personalizzazione Slot & Header / Separatori Sezioni")]
    [Tooltip("Prefab personalizzato per gli slot dei potenziamenti della stazione. Se non assegnato, usa slotPrefab delle ricerche.")]
    public StationPieceSlotUI customSlotPrefab;

    [Tooltip("Prefab personalizzato per i separatori di sezione della stazione. Se non assegnato, usa headerPrefab predefinito.")]
    public ResearchTierHeaderUI customHeaderPrefab;

    [Tooltip("Mostra i pannelli separatori sopra le sezioni della stazione")]
    public bool showSectionHeaders = true;

    [Header("Testi Sezione: Anello Orbitale")]
    public string ringHeaderTitle = "--- ANELLO ORBITALE PLANETARIO ---";
    public string ringHeaderSubtitle = "COSTRUZIONE ANELLO 360°";

    [Header("Testi Sezione: Dock Sonde")]
    public string dockHeaderTitle = "--- DOCK SONDE ORBITALE ---";
    public string dockHeaderSubtitle = "MOLO E HANGAR DI LANCIO";

    [Header("Testi Sezione: Motori Stazione")]
    public string enginesHeaderTitle = "--- MOTORI DELLA STAZIONE SPAZIALE ---";
    public string enginesHeaderSubtitle = "PROPULSIONE E MANOVRA ORBITALE";

    [Header("Cantieri di Costruzione Attivi")]
    public List<StationConstructionJob> activeJobs = new List<StationConstructionJob>();

    [Header("Tempi di Costruzione Globali (Modificabili)")]
    [Tooltip("Se attivo, applica a Anello, Dock e Moduli un tempo unico fisso (con eccezione per il Livello 1 introduttivo).")]
    public bool useUnifiedConstructionTimes = true;

    [Tooltip("Durata in secondi per il Livello 1 / Stadio 1 introduttivo di ogni struttura (default 10s).")]
    [Min(0f)]
    public float introLevel1ConstructionSeconds = 10f;

    [Tooltip("Durata unica fissa in secondi dal Livello 2 / Stadio 2 in poi (default 10s).")]
    [Min(0f)]
    public float standardConstructionSeconds = 10f;

    public static bool TryGetUnifiedConstructionTime(int currentLevel, out float seconds)
    {
        if (_instance != null && _instance.useUnifiedConstructionTimes)
        {
            seconds = currentLevel <= 0
                ? Mathf.Max(0f, _instance.introLevel1ConstructionSeconds)
                : Mathf.Max(0f, _instance.standardConstructionSeconds);
            return true;
        }

        seconds = 0f;
        return false;
    }

    public event Action<StationConstructionJob> OnConstructionStarted;
    public event Action<StationPieceItem> OnConstructionCompleted;

    private List<StationPieceSlotUI> _activeSlots = new List<StationPieceSlotUI>();
    private bool _isInitialized = false;
    private bool _isLoaded = false;
    public bool IsLoaded => _isLoaded;

    public void ResetAllForHardReset()
    {
        activeJobs.Clear();
        if (allPieces != null)
        {
            for (int i = 0; i < allPieces.Count; i++)
            {
                if (allPieces[i] != null) allPieces[i].currentLevel = 0;
            }
        }
        _isLoaded = false;
        UpdateAllModuleVisualsInScene();
        if (DroneManager.Instance != null)
        {
            DroneManager.Instance.SyncMaxActiveTheories();
        }
        RefreshAllSlots();
    }

    public bool IsPieceUnderConstruction(string pieceId)
    {
        if (activeJobs == null || activeJobs.Count == 0 || string.IsNullOrEmpty(pieceId)) return false;
        for (int i = 0; i < activeJobs.Count; i++)
        {
            var j = activeJobs[i];
            if (j != null && j.pieceId == pieceId && !j.IsCompleted)
            {
                return true;
            }
        }
        return false;
    }

    public StationConstructionJob GetActiveJob(string pieceId)
    {
        if (activeJobs == null || activeJobs.Count == 0 || string.IsNullOrEmpty(pieceId)) return null;
        for (int i = 0; i < activeJobs.Count; i++)
        {
            var j = activeJobs[i];
            if (j != null && j.pieceId == pieceId && !j.IsCompleted)
            {
                return j;
            }
        }
        return null;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        _isApplicationQuitting = false;

        if (StationConstructionVisualController.Instance == null)
        {
            var visualCtrl = FindFirstObjectByType<StationConstructionVisualController>();
            if (visualCtrl == null)
            {
                gameObject.AddComponent<StationConstructionVisualController>();
            }
        }

        if (StationConstructionHUDManager.Instance == null)
        {
            var hudCtrl = FindFirstObjectByType<StationConstructionHUDManager>();
            if (hudCtrl == null)
            {
                gameObject.AddComponent<StationConstructionHUDManager>();
            }
        }

        InitializeDatabase();
    }

    private void OnApplicationQuit()
    {
        _isApplicationQuitting = true;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void Start()
    {
        // Se GameManager è presente, è lui a chiamare centralmente LoadData durante il caricamento coordinato del gioco
        if (GameManager.Instance == null && !_isLoaded && SaveManager.SaveFileExists())
        {
            SaveData data = SaveManager.Load();
            if (data != null)
            {
                LoadData(data);
            }
        }

        UpdateIridiumVaultVisibility();
        UpdateSuperCondenserVisibility();
        UpdateTheoryAstrolabeVisibility();
    }

    private void Update()
    {
        if (activeJobs == null || activeJobs.Count == 0) return;

        bool anyCompleted = false;
        for (int i = activeJobs.Count - 1; i >= 0; i--)
        {
            var job = activeJobs[i];
            if (job != null && job.IsCompleted)
            {
                CompleteJob(job);
                activeJobs.RemoveAt(i);
                anyCompleted = true;
            }
        }

        if (anyCompleted)
        {
            RefreshAllSlots();
        }
    }

    /// <summary>
    /// Inizializza il catalogo con la megastruttura progressiva dell'anello orbitale e i 5 moduli funzionali.
    /// I dati vengono letti direttamente dall'Inspector di OrbitalMegastructureManager e da StationModuleConfig (se presenti in scena),
    /// oppure inizializzati con valori predefiniti bilanciati.
    /// </summary>
    public void InitializeDatabase()
    {
        if (_isInitialized && allPieces.Count > 0) return;
        allPieces.Clear();

        // =========================================================================
        // 1. ANELLO ORBITALE PLANETARIO (Progressione multi-tier espandibile a 40+ stadi)
        // =========================================================================
        var ringPiece = new StationPieceItem
        {
            id = "orbital_ring",
            title = "Anello Orbitale Planetario",
            description = "Megastruttura dell'Anello Orbitale ultimata al massimo potenziale! Tutte le Fasce e i moltiplicatori di risonanza su Produzione & Logistica sono attivi.",
            category = StationPieceCategory.OrbitalRing,
            currency = StationPieceCurrency.Energy,
            baseCost = 2500,
            costMultiplier = 1.0f,
            currentLevel = 0,
            maxLevel = OrbitalMegastructureManager.DefaultTotalRingStages,
            ringStageIndex = -1,
            prerequisiteId = "",
            iconName = "saturn"
        };

        PopulateRingStagesFromManagerOrDefaults(ringPiece);

        allPieces.Add(ringPiece);

        // =========================================================================
        // 2. DOCK DELLE SONDE (Singola ricerca progressiva a 3 stadi con modelli 3D e valute configurabili)
        // =========================================================================
        var dockPiece = new StationPieceItem
        {
            id = "probe_dock",
            title = "Dock Sonde Orbitale",
            description = "Hangar e moli di attracco per sonde spaziali completati al massimo livello (3/3). 3 Sonde attive e -15% durata voli.",
            category = StationPieceCategory.ProbeDock,
            currency = StationPieceCurrency.Energy,
            baseCost = 500,
            costMultiplier = 1.0f,
            currentLevel = 0,
            maxLevel = 3,
            ringStageIndex = -1,
            prerequisiteId = "",
            iconName = "probe_dock"
        };

        if (OrbitalDockManager.Instance != null && OrbitalDockManager.Instance.dockStages != null && OrbitalDockManager.Instance.dockStages.Count > 0)
        {
            var dStages = OrbitalDockManager.Instance.dockStages;
            dockPiece.maxLevel = dStages.Count;
            for (int i = 0; i < dStages.Count; i++)
            {
                var s = dStages[i];
                dockPiece.stageConfigs.Add(new RingStageConfig(
                    string.IsNullOrEmpty(s.stageName) ? $"Livello {i + 1}" : s.stageName,
                    s.GetEffectiveDescription(i),
                    s.currency,
                    s.GetParsedCost(i),
                    string.IsNullOrEmpty(s.iconName) ? "probe_dock" : s.iconName,
                    s.GetConstructionTime(i)
                ));
            }
        }
        else
        {
            PopulateDefaultDockStages(dockPiece);
        }

        allPieces.Add(dockPiece);

        // Nota: station_engines rimosso con l'introduzione del Wormhole diretto.

        // =========================================================================
        // 4. MAGAZZINO IRIDIO ORBITALE (Deposito Vault Iridio - Sblocca raccolta asteroidi)
        // =========================================================================
        var vaultPiece = new StationPieceItem
        {
            id = "mod_vault",
            title = "Magazzino Iridio Orbitale",
            description = "Deposito Vault Iridio Orbitale completato al massimo livello (5/5). Massima efficienza di stoccaggio e resa Iridio (+125%).",
            category = StationPieceCategory.StationModule,
            currency = StationPieceCurrency.Energy,
            baseCost = 250,
            costMultiplier = 1.0f,
            currentLevel = 0,
            maxLevel = 5,
            ringStageIndex = -1,
            prerequisiteId = "",
            iconName = "iridium"
        };
        PopulateDefaultVaultStages(vaultPiece);
        allPieces.Add(vaultPiece);

        // =========================================================================
        // 5. SUPER CONDENSATORE ORBITANTE (Flusso energetico dagli emitter + capacità offline)
        // =========================================================================
        var condenserPiece = new StationPieceItem
        {
            id = "mod_condenser",
            title = "Super Condensatore Orbitante",
            description = "Super Condensatore Orbitante potenziato al massimo livello (5/5). Massima capacità di accumulo offline (+125%) e stabilità termica (+0.0025/s).",
            category = StationPieceCategory.StationModule,
            currency = StationPieceCurrency.Energy,
            baseCost = 1000,
            costMultiplier = 1.0f,
            currentLevel = 0,
            maxLevel = 5,
            ringStageIndex = -1,
            prerequisiteId = "",
            iconName = "flash"
        };
        PopulateDefaultCondenserStages(condenserPiece);
        allPieces.Add(condenserPiece);

        // =========================================================================
        // 6. SFERA DATI FISICI / ASTROLABIO 3D (Visualizzazione ed elaborazione Teorie Fisiche)
        // =========================================================================
        var astrolabePiece = new StationPieceItem
        {
            id = "mod_astrolabe",
            title = "Sfera Dati Fisici",
            description = "Sfera Astrolabio 3D completata al massimo potenziale (5/5). 5 anelli orbitali e 5 slot attivi per le Teorie Fisiche.",
            category = StationPieceCategory.StationModule,
            currency = StationPieceCurrency.Energy,
            baseCost = 750,
            costMultiplier = 1.0f,
            currentLevel = 0,
            maxLevel = 5,
            ringStageIndex = -1,
            prerequisiteId = "",
            iconName = "atomic"
        };
        PopulateDefaultAstrolabeStages(astrolabePiece);
        allPieces.Add(astrolabePiece);

        _isInitialized = true;
    }

    private void PopulateDefaultAstrolabeStages(StationPieceItem astrolabePiece)
    {
        astrolabePiece.stageConfigs.Add(new RingStageConfig("Sfera Dati Fisici - Livello 1", "Livello 1/5: Costruisci la Sfera Astrolabio 3D nello spazio per ricevere i Dati dalle sonde e attivare il 1° anello (1 Slot Teoria Fisica).", StationPieceCurrency.Energy, 750, "atomic", 10f));
        astrolabePiece.stageConfigs.Add(new RingStageConfig("Sfera Dati Fisici - Livello 2", "Livello 2/5: Espande il nucleo olografico aggiungendo il 2° anello orbitale (2 Slot Teorie Fisiche).", StationPieceCurrency.PureIridium, 80, "iridium", 10f));
        astrolabePiece.stageConfigs.Add(new RingStageConfig("Sfera Dati Fisici - Livello 3", "Livello 3/5: Matrice ad alta coerenza quantistica con 3° anello orbitale (3 Slot Teorie Fisiche).", StationPieceCurrency.PureIridium, 220, "iridium", 10f));
        astrolabePiece.stageConfigs.Add(new RingStageConfig("Sfera Dati Fisici - Livello 4", "Livello 4/5: Elaboratore sub-spaziale potenziato con 4° anello orbitale (4 Slot Teorie Fisiche).", StationPieceCurrency.PureIridium, 600, "iridium", 10f));
        astrolabePiece.stageConfigs.Add(new RingStageConfig("Sfera Dati Fisici - Livello 5", "Livello 5/5: Sfera Astrolabio 3D al massimo potenziale con 5 anelli orbitali completi (5 Slot Teorie Fisiche).", StationPieceCurrency.PureIridium, 1600, "iridium", 10f));
    }

    private void PopulateDefaultCondenserStages(StationPieceItem condenserPiece)
    {
        condenserPiece.stageConfigs.Add(new RingStageConfig("Super Condensatore - Livello 1", "Livello 1/5: Costruisci il Super Condensatore Orbitante (+25% capacità offline, +0.0005/s raffreddamento passivo).", StationPieceCurrency.Energy, 1000, "flash", 10f));
        condenserPiece.stageConfigs.Add(new RingStageConfig("Super Condensatore - Livello 2", "Livello 2/5: Bobine di contenimento magnetico ad alta densità (+50% capacità offline, +0.0010/s raffreddamento).", StationPieceCurrency.PureIridium, 60, "iridium", 10f));
        condenserPiece.stageConfigs.Add(new RingStageConfig("Super Condensatore - Livello 3", "Livello 3/5: Matrice superconduttrice rinforzata all'Iridio (+75% capacità offline, +0.0015/s raffreddamento).", StationPieceCurrency.PureIridium, 180, "iridium", 10f));
        condenserPiece.stageConfigs.Add(new RingStageConfig("Super Condensatore - Livello 4", "Livello 4/5: Nucleo di accumulo risonante ad alta tensione (+100% capacità offline, +0.0020/s raffreddamento).", StationPieceCurrency.PureIridium, 500, "iridium", 10f));
        condenserPiece.stageConfigs.Add(new RingStageConfig("Super Condensatore - Livello 5", "Livello 5/5: Super Condensatore Orbitante al massimo potenziale (+125% capacità offline, +0.0025/s raffreddamento).", StationPieceCurrency.PureIridium, 1500, "iridium", 10f));
    }

    private void PopulateDefaultVaultStages(StationPieceItem vaultPiece)
    {
        vaultPiece.stageConfigs.Add(new RingStageConfig("Magazzino Iridio - Livello 1", "Livello 1/5: Costruisci il magazzino orbitale per raccogliere Iridio Puro dagli asteroidi (+25% resa Iridio).", StationPieceCurrency.Energy, 250, "iridium", 10f));
        vaultPiece.stageConfigs.Add(new RingStageConfig("Magazzino Iridio - Livello 2", "Livello 2/5: Espande i campi di contenimento magnetico del deposito (+50% resa Iridio su sonde, colonie e asteroidi).", StationPieceCurrency.PureIridium, 50, "iridium", 10f));
        vaultPiece.stageConfigs.Add(new RingStageConfig("Magazzino Iridio - Livello 3", "Livello 3/5: Ottimizza i collettori di cattura orbitale (+75% resa Iridio totale).", StationPieceCurrency.PureIridium, 150, "iridium", 10f));
        vaultPiece.stageConfigs.Add(new RingStageConfig("Magazzino Iridio - Livello 4", "Livello 4/5: Raffinazione ad alta densità nel nucleo del deposito (+100% resa Iridio totale).", StationPieceCurrency.PureIridium, 450, "iridium", 10f));
        vaultPiece.stageConfigs.Add(new RingStageConfig("Magazzino Iridio - Livello 5", "Livello 5/5: Deposito Vault Iridio Orbitale al massimo potenziale (+125% resa Iridio totale).", StationPieceCurrency.PureIridium, 1200, "iridium", 10f));
    }

    private void PopulateRingStagesFromManagerOrDefaults(StationPieceItem ringPiece)
    {
        if (ringPiece == null) return;
        ringPiece.stageConfigs.Clear();

        var stages = (OrbitalMegastructureManager.Instance != null && OrbitalMegastructureManager.Instance.constructionStages != null)
            ? OrbitalMegastructureManager.Instance.constructionStages
            : null;

        int inspectorCount = stages != null ? stages.Count : 0;
        int totalStages = Mathf.Max(OrbitalMegastructureManager.DefaultTotalRingStages, inspectorCount);
        ringPiece.maxLevel = totalStages;

        for (int i = 0; i < totalStages; i++)
        {
            if (i < inspectorCount && stages[i] != null)
            {
                var s = stages[i];
                ringPiece.stageConfigs.Add(new RingStageConfig(
                    string.IsNullOrEmpty(s.stageName) || s.stageName == (i + 1).ToString()
                        ? OrbitalMegastructureManager.GetDefaultStageTitle(i)
                        : s.stageName,
                    s.GetEffectiveDescription(i),
                    s.currency,
                    s.GetParsedCost(i),
                    string.IsNullOrEmpty(s.iconName) ? (s.currency == StationPieceCurrency.PureIridium ? "iridium" : "saturn") : s.iconName,
                    s.GetConstructionTime(i)
                ));
            }
            else
            {
                ringPiece.stageConfigs.Add(OrbitalMegastructureManager.CreateDefaultRingStageConfig(i));
            }
        }
    }

    private void PopulateDefaultRingStages(StationPieceItem ringPiece)
    {
        if (ringPiece == null) return;
        ringPiece.stageConfigs.Clear();
        ringPiece.maxLevel = OrbitalMegastructureManager.DefaultTotalRingStages;
        for (int i = 0; i < OrbitalMegastructureManager.DefaultTotalRingStages; i++)
        {
            ringPiece.stageConfigs.Add(OrbitalMegastructureManager.CreateDefaultRingStageConfig(i));
        }
    }

    private void PopulateDefaultDockStages(StationPieceItem dockPiece)
    {
        dockPiece.stageConfigs.Add(new RingStageConfig("Dock Sonde - Livello 1", "Livello 1/3: Costruisci il primo molo orbitale per le sonde. Riduce il tempo di volo di tutte le missioni del 5% (1 Sonda).", StationPieceCurrency.Energy, 500, "probe_dock", 10f));
        dockPiece.stageConfigs.Add(new RingStageConfig("Dock Sonde - Livello 2", "Livello 2/3: Raddoppia i condotti di attracco e sblocca la 2ª sonda (-10% durata voli).", StationPieceCurrency.PureIridium, 75, "iridium", 10f));
        dockPiece.stageConfigs.Add(new RingStageConfig("Dock Sonde - Livello 3", "Livello 3/3: Hangar Dock Sonde completo a 3 bracci di lancio (-15% durata voli, 3 Sonde).", StationPieceCurrency.PureIridium, 350, "iridium", 10f));
    }

    public void RefreshRingEconomicsFromManager()
    {
        var ringPiece = GetPiece("orbital_ring");
        if (ringPiece == null) return;
        PopulateRingStagesFromManagerOrDefaults(ringPiece);
    }

    public void RefreshDockEconomicsFromManager()
    {
        var dockPiece = GetPiece("probe_dock");
        if (dockPiece == null || OrbitalDockManager.Instance == null) return;
        var stages = OrbitalDockManager.Instance.dockStages;
        if (stages == null || stages.Count == 0) return;

        dockPiece.stageConfigs.Clear();
        dockPiece.maxLevel = stages.Count;
        for (int i = 0; i < stages.Count; i++)
        {
            var s = stages[i];
            dockPiece.stageConfigs.Add(new RingStageConfig(
                string.IsNullOrEmpty(s.stageName) ? $"Livello {i + 1}" : s.stageName,
                s.GetEffectiveDescription(i),
                s.currency,
                s.GetParsedCost(i),
                string.IsNullOrEmpty(s.iconName) ? "probe_dock" : s.iconName,
                s.GetConstructionTime(i)
            ));
        }
    }

    private void PopulateDefaultEnginesStages(StationPieceItem enginesPiece)
    {
        enginesPiece.stageConfigs.Add(new RingStageConfig("Motori Stazione - Livello 1", "Livello 1/3: Installa i propulsori a ioni di assetto e orientamento orbitale della stazione.", StationPieceCurrency.Energy, 1e11, "Engine_Icons/engine_ring_t1", 10f));
        enginesPiece.stageConfigs.Add(new RingStageConfig("Motori Stazione - Livello 2", "Livello 2/3: Propulsori vettoriali al plasma per correzioni dinamiche e stabilizzazione gravitazionale.", StationPieceCurrency.PureIridium, 75, "Engine_Icons/engine_ring_t2", 10f));
        enginesPiece.stageConfigs.Add(new RingStageConfig("Motori Stazione - Livello 3", "Livello 3/3: Reattori a fusione termonucleare e curvatura sub-luce. Sistema motori completato.", StationPieceCurrency.Energy, 1e15, "Engine_Icons/engine_ring_t3", 10f));
    }

    public void RefreshEnginesEconomicsFromManager()
    {
        var enginesPiece = GetPiece("station_engines");
        if (enginesPiece == null || OrbitalEnginesManager.Instance == null) return;
        var stages = OrbitalEnginesManager.Instance.engineStages;
        if (stages == null || stages.Count == 0) return;

        enginesPiece.stageConfigs.Clear();
        enginesPiece.maxLevel = stages.Count;
        for (int i = 0; i < stages.Count; i++)
        {
            var s = stages[i];
            enginesPiece.stageConfigs.Add(new RingStageConfig(
                string.IsNullOrEmpty(s.stageName) ? $"Livello {i + 1}" : s.stageName,
                s.GetEffectiveDescription(i),
                s.currency,
                s.GetParsedCost(i),
                string.IsNullOrEmpty(s.iconName) ? $"Engine_Icons/engine_ring_t{i + 1}" : s.iconName,
                s.GetConstructionTime(i)
            ));
        }
    }

    private StationPieceItem CreateOrGetModuleItem(StationModuleConfig[] sceneConfigs, string defaultId, StationModuleType type,
        string defaultTitle, string defaultDesc, StationPieceCurrency defaultCurr, BigDouble defaultBaseCost, float defaultMultiplier, int defaultMaxLvl, string defaultIcon,
        float defaultBaseTime = 10f, float defaultTimeMultiplier = 1.0f)
    {
        StationModuleConfig matchedConfig = null;
        if (sceneConfigs != null)
        {
            foreach (var cfg in sceneConfigs)
            {
                if (cfg != null && (cfg.GetModuleId() == defaultId || cfg.moduleType == type))
                {
                    matchedConfig = cfg;
                    break;
                }
            }
        }

        if (matchedConfig != null)
        {
            return new StationPieceItem
            {
                id = defaultId,
                title = !string.IsNullOrEmpty(matchedConfig.moduleTitle) ? matchedConfig.moduleTitle : defaultTitle,
                description = !string.IsNullOrEmpty(matchedConfig.description) ? matchedConfig.description : defaultDesc,
                category = StationPieceCategory.StationModule,
                currency = matchedConfig.currency,
                baseCost = matchedConfig.GetParsedBaseCost(),
                costMultiplier = matchedConfig.costMultiplier > 0 ? matchedConfig.costMultiplier : defaultMultiplier,
                maxLevel = matchedConfig.maxLevel > 0 ? matchedConfig.maxLevel : defaultMaxLvl,
                baseConstructionTime = matchedConfig.baseConstructionTime > 0 ? matchedConfig.baseConstructionTime : defaultBaseTime,
                timeMultiplier = matchedConfig.timeMultiplier > 0 ? matchedConfig.timeMultiplier : defaultTimeMultiplier,
                ringStageIndex = -1,
                prerequisiteId = "",
                iconName = !string.IsNullOrEmpty(matchedConfig.iconName) ? matchedConfig.iconName : defaultIcon
            };
        }

        return new StationPieceItem
        {
            id = defaultId,
            title = defaultTitle,
            description = defaultDesc,
            category = StationPieceCategory.StationModule,
            currency = defaultCurr,
            baseCost = defaultBaseCost,
            costMultiplier = defaultMultiplier,
            maxLevel = defaultMaxLvl,
            baseConstructionTime = defaultBaseTime,
            timeMultiplier = defaultTimeMultiplier,
            ringStageIndex = -1,
            prerequisiteId = "",
            iconName = defaultIcon
        };
    }

    public void UpdateModuleVisualsInScene(string moduleId, int level, bool instant = false)
    {
        var configs = FindObjectsByType<StationModuleConfig>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (configs != null)
        {
            foreach (var cfg in configs)
            {
                if (cfg != null && cfg.GetModuleId() == moduleId)
                {
                    cfg.UpdateVisuals(level);
                }
            }
        }

        if (moduleId == "mod_vault")
        {
            UpdateIridiumVaultVisibility(instant);
        }
        else if (moduleId == "mod_condenser")
        {
            UpdateSuperCondenserVisibility(instant);
        }
        else if (moduleId == "mod_astrolabe")
        {
            UpdateTheoryAstrolabeVisibility(instant);
        }
    }

    public void UpdateAllModuleVisualsInScene(bool instant = true)
    {
        var configs = FindObjectsByType<StationModuleConfig>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (configs != null)
        {
            foreach (var cfg in configs)
            {
                if (cfg != null)
                {
                    string modId = cfg.GetModuleId();
                    if (IsPieceUnderConstruction(modId)) continue;
                    int lvl = GetPieceLevel(modId);
                    cfg.UpdateVisuals(lvl);
                }
            }
        }

        UpdateIridiumVaultVisibility(instant);
        UpdateSuperCondenserVisibility(instant);
        UpdateTheoryAstrolabeVisibility(instant);
    }

    public bool IsTheoryAstrolabeBuilt()
    {
        return GetPieceLevel("mod_astrolabe") > 0;
    }

    public static bool IsTheoryAstrolabeReady()
    {
        if (_instance != null)
        {
            return _instance.IsTheoryAstrolabeBuilt();
        }

        OrbitalStationManager found = FindFirstObjectByType<OrbitalStationManager>();
        if (found != null)
        {
            _instance = found;
            return found.IsTheoryAstrolabeBuilt();
        }

        return false;
    }

    public void UpdateTheoryAstrolabeVisibility(bool instantScale = true)
    {
        TheoryAstrolabeController astrolabe = FindFirstObjectByType<TheoryAstrolabeController>(FindObjectsInactive.Include);
        if (astrolabe == null) return;

        int level = GetPieceLevel("mod_astrolabe");
        astrolabe.ApplyStageLevel(Mathf.Max(1, level), instantScale);

        bool isBuilt = IsTheoryAstrolabeBuilt();
        bool isBuilding = IsPieceUnderConstruction("mod_astrolabe");
        astrolabe.SetAstrolabeVisible(isBuilt || isBuilding, isBuilt);
    }

    public bool IsIridiumVaultBuilt()
    {
        return GetPieceLevel("mod_vault") > 0;
    }

    public static bool IsIridiumVaultReady()
    {
        if (_instance != null)
        {
            return _instance.IsIridiumVaultBuilt();
        }

        OrbitalStationManager found = FindFirstObjectByType<OrbitalStationManager>();
        if (found != null)
        {
            _instance = found;
            return found.IsIridiumVaultBuilt();
        }

        if (StationBonuses.Instance != null)
        {
            return StationBonuses.Instance.VaultLevel > 0;
        }

        return false;
    }

    public void UpdateIridiumVaultVisibility(bool instantScale = true)
    {
        IridiumVaultController vault = FindFirstObjectByType<IridiumVaultController>(FindObjectsInactive.Include);
        if (vault == null) return;

        int level = GetPieceLevel("mod_vault");
        vault.ApplyStageLevel(Mathf.Max(1, level), instantScale);

        bool isBuilt = IsIridiumVaultBuilt();
        bool isBuilding = IsPieceUnderConstruction("mod_vault");
        vault.SetVaultVisible(isBuilt || isBuilding, isBuilt);
    }

    public bool IsSuperCondenserBuilt()
    {
        return GetPieceLevel("mod_condenser") > 0;
    }

    /// <summary>
    /// Sblocca gratuitamente il Super Condensatore Orbitante al Livello 1 durante il tutorial iniziale,
    /// facendolo comparire nello spazio come se fosse stato costruito dal menu Stazione
    /// e mantenendolo potenziabile ai livelli 2-5.
    /// </summary>
    public bool UnlockCondenserLevel1FreeForTutorial(bool playRevealAnimation = true)
    {
        InitializeDatabase();
        var piece = GetPiece("mod_condenser");
        if (piece == null) return false;
        if (piece.currentLevel >= 1) return false;

        if (activeJobs != null)
        {
            activeJobs.RemoveAll(j => j != null && j.pieceId == "mod_condenser");
        }

        piece.currentLevel = 1;
        ApplyModuleBonus(piece);
        UpdateModuleVisualsInScene("mod_condenser", piece.currentLevel);

        if (StationBonuses.Instance != null)
        {
            StationBonuses.Instance.ApplyAllBonuses();
        }

        if (playRevealAnimation && StationConstructionVisualController.Instance != null)
        {
            StationConstructionVisualController.Instance.PlayTutorialRevealAnimation("mod_condenser", 0.9f);
        }

        RefreshAllSlots();
        OnConstructionCompleted?.Invoke(piece);

        if (GameManager.Instance != null && GameManager.Instance.IsGameFullyLoaded)
        {
            GameManager.Instance.SaveGame();
        }

        Debug.Log("<color=cyan>[OrbitalStationManager]</color> Super Condensatore Liv. 1 sbloccato automaticamente al termine della prima particella.");
        return true;
    }

    public static bool IsSuperCondenserReady()
    {
        if (_instance != null)
        {
            return _instance.IsSuperCondenserBuilt();
        }

        OrbitalStationManager found = FindFirstObjectByType<OrbitalStationManager>();
        if (found != null)
        {
            _instance = found;
            return found.IsSuperCondenserBuilt();
        }

        if (StationBonuses.Instance != null)
        {
            return StationBonuses.Instance.CondenserLevel > 0;
        }

        return false;
    }

    public void UpdateSuperCondenserVisibility(bool instantScale = true)
    {
        SuperCondenserController condenser = FindFirstObjectByType<SuperCondenserController>(FindObjectsInactive.Include);
        if (condenser == null) return;

        int level = GetPieceLevel("mod_condenser");
        condenser.ApplyStageLevel(Mathf.Max(1, level), instantScale);

        bool isBuilt = IsSuperCondenserBuilt();
        bool isBuilding = IsPieceUnderConstruction("mod_condenser");
        condenser.SetCondenserVisible(isBuilt || isBuilding, isBuilt);
    }

    public StationPieceItem GetPiece(string id)
    {
        return allPieces.Find(p => p.id == id);
    }

    public int GetPieceLevel(string id)
    {
        var piece = GetPiece(id);
        return piece != null ? piece.currentLevel : 0;
    }

    /// <summary>
    /// Restituisce quanti segmenti dell'anello sono stati costruiti (da 0 a 40).
    /// </summary>
    public int GetBuiltRingSegmentsCount()
    {
        var ring = GetPiece("orbital_ring");
        if (ring != null) return ring.currentLevel;

        int count = 0;
        for (int i = 0; i < allPieces.Count; i++)
        {
            var p = allPieces[i];
            if (p != null && p.category == StationPieceCategory.OrbitalRing && p.currentLevel > 0)
            {
                count = Mathf.Max(count, p.currentLevel);
            }
        }
        return count;
    }

    /// <summary>
    /// Restituisce lo stadio massimo costruito per la megastruttura 3D (-1 se nessun pezzo è costruito).
    /// </summary>
    public int GetHighestBuiltRingStageIndex()
    {
        var ring = GetPiece("orbital_ring");
        if (ring != null && ring.currentLevel > 0)
        {
            return ring.currentLevel - 1; // 0..39
        }
        return -1;
    }

    /// <summary>
    /// Costruisce gli slot visivi nella scrollview della scheda Stazione Spaziale.
    /// </summary>
    public void BuildStationUI(Transform container, ResearchSlotUI slotPrefab, ResearchTierHeaderUI headerPrefab)
    {
        if (container == null || (customSlotPrefab == null && slotPrefab == null)) return;

        // Pulizia
        _activeSlots.Clear();
        List<GameObject> toDestroy = new List<GameObject>();
        foreach (Transform child in container) toDestroy.Add(child.gameObject);
        foreach (var g in toDestroy)
        {
            if (Application.isPlaying) Destroy(g);
            else DestroyImmediate(g);
        }

        InitializeDatabase();
        RefreshRingEconomicsFromManager();
        RefreshDockEconomicsFromManager();
        RefreshEnginesEconomicsFromManager();

        var headerToUse = customHeaderPrefab != null ? customHeaderPrefab : headerPrefab;

        // 1. SEZIONE ANELLO ORBITALE
        if (showSectionHeaders && headerToUse != null && !string.IsNullOrEmpty(ringHeaderTitle))
        {
            ResearchTierHeaderUI headerRing = Instantiate(headerToUse, container);
            headerRing.transform.localScale = Vector3.one;
            headerRing.SetupCustom(ringHeaderTitle, ringHeaderSubtitle);
        }

        foreach (var piece in allPieces)
        {
            if (piece.category != StationPieceCategory.OrbitalRing) continue;
            CreateStationSlot(container, slotPrefab, piece);
        }

        // 2. SEZIONE DOCK SONDE ORBITALE
        if (showSectionHeaders && headerToUse != null && !string.IsNullOrEmpty(dockHeaderTitle))
        {
            ResearchTierHeaderUI headerDock = Instantiate(headerToUse, container);
            headerDock.transform.localScale = Vector3.one;
            headerDock.SetupCustom(dockHeaderTitle, dockHeaderSubtitle);
        }

        foreach (var piece in allPieces)
        {
            if (piece.category != StationPieceCategory.ProbeDock) continue;
            CreateStationSlot(container, slotPrefab, piece);
        }

        // 3. SEZIONE MOTORI DELLA STAZIONE SPAZIALE
        if (showSectionHeaders && headerToUse != null && !string.IsNullOrEmpty(enginesHeaderTitle))
        {
            ResearchTierHeaderUI headerEngines = Instantiate(headerToUse, container);
            headerEngines.transform.localScale = Vector3.one;
            headerEngines.SetupCustom(enginesHeaderTitle, enginesHeaderSubtitle);
        }

        foreach (var piece in allPieces)
        {
            if (piece.category != StationPieceCategory.StationEngines) continue;
            CreateStationSlot(container, slotPrefab, piece);
        }

        // 4. SEZIONE MODULI DELLA STAZIONE SPAZIALE (Attiva solo se ci sono moduli registrati)
        bool hasModules = allPieces.Exists(p => p.category == StationPieceCategory.StationModule);
        if (hasModules)
        {
            if (showSectionHeaders && headerToUse != null)
            {
                ResearchTierHeaderUI headerMods = Instantiate(headerToUse, container);
                headerMods.transform.localScale = Vector3.one;
                headerMods.SetupCustom("--- MODULI STAZIONE SPAZIALE ---", "STRUTTURE & DEPOSITI ORBITALI");
            }

            foreach (var piece in allPieces)
            {
                if (piece.category != StationPieceCategory.StationModule) continue;
                CreateStationSlot(container, slotPrefab, piece);
            }
        }

        RefreshAllSlots();
    }

    private void CreateStationSlot(Transform container, ResearchSlotUI fallbackSlotPrefab, StationPieceItem piece)
    {
        StationPieceSlotUI pieceUI;

        if (customSlotPrefab != null)
        {
            pieceUI = Instantiate(customSlotPrefab, container);
            pieceUI.transform.localScale = Vector3.one;
        }
        else
        {
            ResearchSlotUI slotGO = Instantiate(fallbackSlotPrefab, container);
            slotGO.transform.localScale = Vector3.one;

            // Disabilita ResearchSlotUI originale per evitare conflitti con la logica ricerche
            slotGO.enabled = false;

            pieceUI = slotGO.gameObject.GetComponent<StationPieceSlotUI>();
            if (pieceUI == null) pieceUI = slotGO.gameObject.AddComponent<StationPieceSlotUI>();
        }

        pieceUI.Setup(piece, OnSlotBuyClicked);
        _activeSlots.Add(pieceUI);
    }

    private void OnSlotBuyClicked(StationPieceItem piece)
    {
        if (piece == null) return;
        if (IsPieceUnderConstruction(piece.id))
        {
            // La costruzione non può essere accelerata con Iridio: il giocatore deve attendere il completamento del cantiere.
            return;
        }
        TryBuyPiece(piece);
    }

    /// <summary>
    /// Acquista attivamente un pezzo della stazione spaziale o dell'anello orbitale
    /// spendendo Energia o Iridio Puro tramite GameManager ed avviando il lavoro di cantiere.
    /// </summary>
    public bool TryBuyPiece(StationPieceItem piece)
    {
        if (piece == null || piece.IsMaxed()) return false;
        if (!piece.IsUnlocked(this)) return false;
        if (GameManager.Instance == null) return false;
        if (IsPieceUnderConstruction(piece.id)) return false;

        BigDouble cost = piece.GetCost();
        StationPieceCurrency curr = piece.GetCurrency();
        bool success = false;

        if (curr == StationPieceCurrency.Energy)
        {
            success = GameManager.Instance.TrySpend(cost);
        }
        else if (curr == StationPieceCurrency.PureIridium)
        {
            success = GameManager.Instance.TrySpendPureIridium(cost, saveImmediately: false);
        }

        if (!success) return false;

        float constructionTime = piece.GetConstructionTime();
        if (constructionTime <= 0f)
        {
            var instantJob = new StationConstructionJob
            {
                pieceId = piece.id,
                targetLevel = piece.currentLevel + 1,
                startTimestampUTC = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                durationSeconds = 0f
            };
            CompleteJob(instantJob);
        }
        else
        {
            var job = new StationConstructionJob
            {
                pieceId = piece.id,
                targetLevel = piece.currentLevel + 1,
                startTimestampUTC = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                startTimestampMsUTC = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                durationSeconds = constructionTime
            };
            activeJobs.Add(job);
            OnConstructionStarted?.Invoke(job);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.SaveGame();
            }

            Debug.Log($"<color=cyan>[OrbitalStationManager]</color> Cantiere avviato per '{piece.title}' (Stadio/Livello {job.targetLevel})! Durata: {piece.GetFormattedConstructionTime()}");
        }

        RefreshAllSlots();
        return true;
    }

    /// <summary>
    /// Completa un lavoro di cantiere, incrementa il livello della struttura,
    /// attiva i modelli 3D definitivi e applica i bonus all'economia.
    /// </summary>
    public void CompleteJob(StationConstructionJob job, bool triggerSave = true)
    {
        if (job == null) return;
        var piece = GetPiece(job.pieceId);
        if (piece == null) return;

        piece.currentLevel = Mathf.Clamp(job.targetLevel, piece.currentLevel, piece.maxLevel);

        // 1. Se pezzo dell'anello: attiva progressivamente il modello 3D nello spazio
        if (piece.category == StationPieceCategory.OrbitalRing)
        {
            int highestStage = GetHighestBuiltRingStageIndex();
            if (OrbitalMegastructureManager.Instance != null && highestStage >= 0)
            {
                OrbitalMegastructureManager.Instance.UpdateVisuals(highestStage);
            }
        }
        // 2. Se dock delle sonde: attiva il modello 3D del dock (Level_1..Level_3) e applica bonus durata sonde
        else if (piece.category == StationPieceCategory.ProbeDock)
        {
            if (OrbitalDockManager.Instance != null)
            {
                OrbitalDockManager.Instance.UpdateVisuals(piece.currentLevel);
            }
            if (StationBonuses.Instance != null)
            {
                StationBonuses.Instance.UpgradeLogisticsBay(1);
            }
        }
        // 3. Motori stazione dismessi con il passaggio al Wormhole diretto.
        else if (piece.category == StationPieceCategory.StationEngines)
        {
            if (OrbitalEnginesManager.Instance != null)
            {
                OrbitalEnginesManager.Instance.DisableAllModels();
            }
        }
        // 4. Se modulo: applica immediatamente i bonus a StationBonuses
        else if (piece.category == StationPieceCategory.StationModule)
        {
            ApplyModuleBonus(piece);
            UpdateModuleVisualsInScene(piece.id, piece.currentLevel, instant: false);
            if (piece.id == "mod_astrolabe" && DroneManager.Instance != null)
            {
                DroneManager.Instance.SyncMaxActiveTheories();
            }
        }

        // Ricalcola caps ed economia globale
        if (StationBonuses.Instance != null)
        {
            StationBonuses.Instance.ApplyAllBonuses();
        }

        // Salvataggio immediato dello stato se richiesto e se il gioco è a runtime pronto
        if (triggerSave && GameManager.Instance != null && GameManager.Instance.IsGameFullyLoaded)
        {
            GameManager.Instance.SaveGame();
        }

        OnConstructionCompleted?.Invoke(piece);
        Debug.Log($"<color=cyan>[OrbitalStationManager]</color> Cantiere ultimato per '{piece.title}'! Nuovo livello: {piece.currentLevel}");
    }

    /// <summary>
    /// Deprecato: L'accelerazione con Iridio è stata rimossa dal design.
    /// Il giocatore deve attendere il completamento naturale del cantiere.
    /// </summary>
    public bool TryInstantCompleteWithIridium(string pieceId)
    {
        return false;
    }

    private void ApplyModuleBonus(StationPieceItem piece)
    {
        if (StationBonuses.Instance == null || piece == null) return;

        switch (piece.id)
        {
            case "mod_logistics":
                StationBonuses.Instance.UpgradeLogisticsBay(1);
                break;
            case "mod_comm":
                StationBonuses.Instance.UpgradeCommunicationModule(1);
                break;
            case "mod_lab":
                StationBonuses.Instance.UpgradeOrbitalLab(1);
                break;
            case "mod_solar":
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.StationCoolingBonus += 0.15f;
                }
                break;
            case "mod_vault":
                if (StationBonuses.Instance != null)
                {
                    StationBonuses.Instance.SetVaultLevel(piece.currentLevel);
                }
                break;
            case "mod_condenser":
                if (StationBonuses.Instance != null)
                {
                    StationBonuses.Instance.SetCondenserLevel(piece.currentLevel);
                }
                break;
        }
    }

    /// <summary>
    /// Aggiorna tutti gli slot della stazione (testi, livelli, costi e affordability).
    /// </summary>
    public void RefreshAllSlots()
    {
        _activeSlots.RemoveAll(s => s == null);
        for (int i = 0; i < _activeSlots.Count; i++)
        {
            _activeSlots[i].RefreshUI();
        }
    }

    /// <summary>
    /// Controllo rapido affordability senza riallocare testi (eseguito ad ogni tick dell'economia).
    /// </summary>
    public void RefreshAffordability()
    {
        for (int i = 0; i < _activeSlots.Count; i++)
        {
            if (_activeSlots[i] != null)
            {
                _activeSlots[i].RefreshAffordability();
            }
        }
    }

    // =========================================================================
    // SALVATAGGIO & CARICAMENTO (Prestigio Permanente)
    // =========================================================================
    public void SaveData(SaveData data)
    {
        if (data == null) return;
        InitializeDatabase();

        int highestRing = GetHighestBuiltRingStageIndex();
        if (highestRing >= 0 || data.orbitalStationVisualStage < 0)
        {
            data.orbitalStationVisualStage = highestRing;
        }

        data.stationLogisticsBayLevel = Mathf.Max(1, 1 + GetPieceLevel("probe_dock"));
        int commLvl = GetPieceLevel("mod_comm");
        if (commLvl > 0) data.stationCommunicationLevel = commLvl;
        int labLvl = GetPieceLevel("mod_lab");
        if (labLvl > 0) data.stationOrbitalLabLevel = labLvl;
        int vaultLvl = GetPieceLevel("mod_vault");
        data.stationVaultLevel = vaultLvl;
        int solarLvl = GetPieceLevel("mod_solar");
        if (solarLvl > 0) data.stationSolarLevel = solarLvl;
        int condenserLvl = GetPieceLevel("mod_condenser");
        data.stationCondenserLevel = condenserLvl;
        int astrolabeLvl = GetPieceLevel("mod_astrolabe");
        data.stationAstrolabeLevel = astrolabeLvl;

        if (data.purchasedStationPieces == null) data.purchasedStationPieces = new List<string>();
        data.purchasedStationPieces.Clear();

        for (int i = 0; i < allPieces.Count; i++)
        {
            var p = allPieces[i];
            if (p != null && p.currentLevel > 0)
            {
                data.purchasedStationPieces.Add($"{p.id}:{p.currentLevel}");
            }
        }

        // Salvataggio dei cantieri di costruzione in corso
        if (data.activeStationConstructions == null) data.activeStationConstructions = new List<StationConstructionSaveData>();
        data.activeStationConstructions.Clear();

        for (int i = 0; i < activeJobs.Count; i++)
        {
            var j = activeJobs[i];
            if (j != null && !j.IsCompleted)
            {
                data.activeStationConstructions.Add(new StationConstructionSaveData
                {
                    pieceId = j.pieceId,
                    targetLevel = j.targetLevel,
                    startTimestampUTC = j.startTimestampUTC,
                    durationSeconds = j.durationSeconds
                });
            }
        }
    }

    public void LoadData(SaveData data)
    {
        if (data == null) return;
        InitializeDatabase();

        int legacyRingCount = 0;

        // 1. Ripristino da lista salvata
        if (data.purchasedStationPieces != null && data.purchasedStationPieces.Count > 0)
        {
            foreach (var entry in data.purchasedStationPieces)
            {
                if (string.IsNullOrEmpty(entry)) continue;
                string[] parts = entry.Split(':');
                if (parts.Length >= 2 && int.TryParse(parts[1], out int lvl))
                {
                    string id = parts[0];
                    if (id == "orbital_ring")
                    {
                        var p = GetPiece("orbital_ring");
                        if (p != null) p.currentLevel = Mathf.Clamp(lvl, 0, p.maxLevel);
                    }
                    else if (id == "probe_dock" || id == "mod_logistics")
                    {
                        var p = GetPiece("probe_dock");
                        if (p != null) p.currentLevel = Mathf.Clamp(lvl, 0, p.maxLevel);
                    }
                    else if (id.StartsWith("ring_"))
                    {
                        // Retrocompatibilità: se c'erano vecchi ID ring_01..ring_08
                        legacyRingCount++;
                    }
                    else
                    {
                        var p = GetPiece(id);
                        if (p != null) p.currentLevel = Mathf.Clamp(lvl, 0, p.maxLevel);
                    }
                }
            }
        }

        // 2. Ripristino e migrazione retrocompatibile da campi singoli
        var ring = GetPiece("orbital_ring");
        if (ring != null)
        {
            if (legacyRingCount > ring.currentLevel)
            {
                ring.currentLevel = Mathf.Clamp(legacyRingCount, 0, ring.maxLevel);
            }
            if (data.orbitalStationVisualStage >= 0)
            {
                int stageLevel = data.orbitalStationVisualStage + 1;
                if (stageLevel > ring.currentLevel)
                {
                    ring.currentLevel = Mathf.Clamp(stageLevel, 0, ring.maxLevel);
                }
            }
        }

        var dock = GetPiece("probe_dock");
        if (dock != null && data.stationLogisticsBayLevel > 1 && dock.currentLevel == 0)
        {
            dock.currentLevel = Mathf.Clamp(data.stationLogisticsBayLevel - 1, 0, dock.maxLevel);
        }

        var modComm = GetPiece("mod_comm");
        if (modComm != null && data.stationCommunicationLevel > 0)
        {
            modComm.currentLevel = Mathf.Max(modComm.currentLevel, data.stationCommunicationLevel);
        }

        var modLab = GetPiece("mod_lab");
        if (modLab != null && data.stationOrbitalLabLevel > 0)
        {
            modLab.currentLevel = Mathf.Max(modLab.currentLevel, data.stationOrbitalLabLevel);
        }

        var modVault = GetPiece("mod_vault");
        if (modVault != null && data.stationVaultLevel > 0)
        {
            modVault.currentLevel = Mathf.Max(modVault.currentLevel, data.stationVaultLevel);
        }

        var modSolar = GetPiece("mod_solar");
        if (modSolar != null && data.stationSolarLevel > 0)
        {
            modSolar.currentLevel = Mathf.Max(modSolar.currentLevel, data.stationSolarLevel);
        }

        var modCondenser = GetPiece("mod_condenser");
        if (modCondenser != null && data.stationCondenserLevel > 0)
        {
            modCondenser.currentLevel = Mathf.Max(modCondenser.currentLevel, data.stationCondenserLevel);
        }

        var modAstrolabe = GetPiece("mod_astrolabe");
        if (modAstrolabe != null && data.stationAstrolabeLevel > 0)
        {
            modAstrolabe.currentLevel = Mathf.Clamp(Mathf.Max(modAstrolabe.currentLevel, data.stationAstrolabeLevel), 0, modAstrolabe.maxLevel);
        }

        // 3. Ripristino dei cantieri attivi e completamento offline
        activeJobs.Clear();
        if (data.activeStationConstructions != null && data.activeStationConstructions.Count > 0)
        {
            long nowUTC = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            foreach (var saved in data.activeStationConstructions)
            {
                if (saved == null || string.IsNullOrEmpty(saved.pieceId)) continue;
                var piece = GetPiece(saved.pieceId);
                if (piece == null) continue;

                long elapsed = nowUTC - saved.startTimestampUTC;
                if (elapsed >= saved.durationSeconds)
                {
                    // Costruzione completata mentre il gioco era chiuso!
                    var jobToComplete = new StationConstructionJob
                    {
                        pieceId = saved.pieceId,
                        targetLevel = saved.targetLevel,
                        startTimestampUTC = saved.startTimestampUTC,
                        durationSeconds = saved.durationSeconds
                    };
                    CompleteJob(jobToComplete, triggerSave: false);
                    Debug.Log($"<color=cyan>[OrbitalStationManager]</color> Costruzione offline di '{piece.title}' completata!");
                }
                else
                {
                    // Costruzione ancora in corso: limita la durata residua al massimo globale di 10s
                    float maxDuration = useUnifiedConstructionTimes
                        ? Mathf.Max(0f, saved.targetLevel <= 1 ? introLevel1ConstructionSeconds : standardConstructionSeconds)
                        : 10f;
                    float targetDuration = saved.durationSeconds;
                    long effectiveStartUTC = saved.startTimestampUTC;
                    if (targetDuration - elapsed > maxDuration)
                    {
                        targetDuration = maxDuration;
                        effectiveStartUTC = nowUTC;
                    }

                    activeJobs.Add(new StationConstructionJob
                    {
                        pieceId = saved.pieceId,
                        targetLevel = saved.targetLevel,
                        startTimestampUTC = effectiveStartUTC,
                        durationSeconds = targetDuration
                    });
                }
            }
        }

        // 4. Ripristino del modello 3D nello spazio attorno al pianeta (Anello)
        int highestStage = GetHighestBuiltRingStageIndex();
        if (OrbitalMegastructureManager.Instance != null)
        {
            if (highestStage >= 0)
            {
                OrbitalMegastructureManager.Instance.UpdateVisuals(highestStage);
            }
            else if (!IsPieceUnderConstruction("orbital_ring"))
            {
                OrbitalMegastructureManager.Instance.SetStage(-1);
            }
        }

        // Ripristino del modello 3D del Dock Sonde
        if (dock != null && OrbitalDockManager.Instance != null)
        {
            OrbitalDockManager.Instance.UpdateVisuals(dock.currentLevel);
        }

        // Motori stazione dismessi: assicura che eventuali modelli legacy restino disattivati
        if (OrbitalEnginesManager.Instance != null)
        {
            OrbitalEnginesManager.Instance.DisableAllModels();
        }

        // 5. Ripristino dei modelli 3D dei moduli stazione
        UpdateAllModuleVisualsInScene();

        // 6. Sincronizzazione precisa livelli moduli con StationBonuses
        if (StationBonuses.Instance != null)
        {
            int dockLevel = GetPieceLevel("probe_dock");
            int commLvl = GetPiece("mod_comm") != null ? GetPieceLevel("mod_comm") : (data.stationCommunicationLevel > 0 ? data.stationCommunicationLevel : 1);
            int labLvl = GetPiece("mod_lab") != null ? GetPieceLevel("mod_lab") : (data.stationOrbitalLabLevel > 0 ? data.stationOrbitalLabLevel : 1);
            int vaultLvl = GetPiece("mod_vault") != null ? GetPieceLevel("mod_vault") : (data.stationVaultLevel > 0 ? data.stationVaultLevel : 0);
            int condenserLvl = GetPiece("mod_condenser") != null ? GetPieceLevel("mod_condenser") : (data.stationCondenserLevel > 0 ? data.stationCondenserLevel : 0);

            StationBonuses.Instance.SetModuleLevels(
                1 + dockLevel,
                commLvl,
                labLvl,
                vaultLvl,
                condenserLvl
            );
        }

        _isLoaded = true;
        if (DroneManager.Instance != null)
        {
            DroneManager.Instance.SyncMaxActiveTheories();
        }
        RefreshAllSlots();
    }
}
