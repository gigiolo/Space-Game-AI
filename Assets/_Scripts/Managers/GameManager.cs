// --- File: _Scripts\Managers\GameManager.cs ---
using UnityEngine;
using BreakInfinity; 
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement; 

public class GameManager : MonoBehaviour
{
    // --- SINGLETON ---
    public static GameManager Instance { get; private set; }

    // --- EVENTI ---
    public event Action OnEconomyUpdated;
    public event Action OnOfflineProductionCalculated;
    public event Action OnFirstInput; 
    public event Action OnStatisticsUpdated; 

    // --- EVENTI TERMODINAMICI ---
    public event Action<float> OnTemperatureChanged;
    public event Action OnMeltdownStarted;
    public event Action OnMeltdownResolved; 

    [Header("--- COLLEGAMENTI ---")]
    public ResearchManager targetResearchManager; 
    public SpaceshipManager spaceshipManager; 
    public UITheme activeTheme; 
    
    public PlanetPopulationVisuals planetVisuals; 
    public GameObject[] emitters;

    [Header("--- BILANCIAMENTO ---")]
    public double offlineProductionRatio = 0.5d;

    [Header("--- PRESTIGE SETTINGS ---")]
    public double prestigeDivisor = 1000000; 
    public double prestigePower = 0.15; 
    public double nodesBonusPerUnit = 0.50; 

    [Header("--- ENERGY BUTTON & DINAMICA TERMICA ---")]
    [Tooltip("Durata in secondi per raggiungere il massimo della SafeZone (default 7.0s).")]
    public float energyButton_RampUpDuration = 7.0f;
    [Tooltip("Moltiplicatore massimo base della SafeZone (default 3.0x).")]
    public float energyButton_MaxMultiplier = 3.0f; 
    [Tooltip("Percentuale extra di moltiplicatore oltre la SafeZone prima del riscaldamento (default 0.15 = +15%).")]
    public float energyButton_OverdriveBonus = 0.15f;
    [Tooltip("Tempo impiegato per salire dal Max SafeZone al picco Max + 15% (default 2.0s).")]
    public float energyButton_OverdriveRampDuration = 2.0f;
    [Tooltip("Durata di riferimento per la salita del calore esponenziale dopo il +15% (default 4.0s).")]
    public float energyButton_HeatSpikeDuration = 4.0f;
    [Tooltip("Tempo di tenuta continuo massimo prima dello stacco di sicurezza (default 15.0s).")]
    public float energyButton_MaxTotalHoldDuration = 15.0f;
    public float energyButton_RampDownDuration = 7.0f;
    public float energyButton_CooldownMultiplier = 1.0f;
    [Tooltip("Calore massimo cumulativo generato durante l'overheat continuo (default 0.38 = +38%).")]
    public float energyButton_MaxHeatBurst = 0.38f;
    [Tooltip("Durata in secondi dell'inerzia termica dopo il rilascio prima dell'inizio del raffreddamento (default 2s).")]
    public float energyButton_ThermalInertiaDuration = 2.0f;
    [Tooltip("Frazione di calore residuo convertita in inerzia termica al rilascio (default 0.35).")]
    public float energyButton_InertiaTransferRatio = 0.35f;
    [Tooltip("Secondi necessari al dischetto per ricaricarsi completamente al 100% (default 7s).")]
    public float energyButton_CondenserRechargeDuration = 7.0f;

    [Header("--- AUDIO ---")]
    [SerializeField] private AudioClip energyClickSound;

    [Header("--- SALVATAGGIO ---")]
    public float autoSaveInterval = 10f; 

    // --- VARIABILI DI GIOCO (RESETTABILI) ---
    public BigDouble CurrentEnergy { get; private set; }
    public BigDouble LifetimeEarnings { get; private set; }
    /// <summary> Energia complessiva prodotta nell'attuale pianeta (si azzera con il cambio pianeta o reset quantico). </summary>
    public BigDouble CurrentPlanetEnergyProduced => LifetimeEarnings;
    public int EmitterCount { get; private set; } 
    public int LogisticsLevel { get; private set; }
    
    // --- VARIABILI PERMANENTI (RESET QUANTISTICO) & STATISTICHE GLOBALI ---
    public BigDouble ScientificNodes { get; private set; } = 0;
    public BigDouble QuantumManipulators { get; private set; } = 0; 
    /// <summary> Energia totale prodotta dall'inizio assoluto del gioco (accumulatore permanente tra pianeti e rinascite). </summary>
    public BigDouble TotalLifetimeEarnings { get; private set; } = 0;
    /// <summary> Numero totale di asteroidi abbattuti/distrutti dal giocatore. </summary>
    public int AsteroidsDestroyed { get; private set; } = 0;
    /// <summary> Numero complessivo di sonde inviate (missioni manuali ed esplorazioni automatiche). </summary>
    public int ProbesSent { get; private set; } = 0; 

    // --- VALUTA IRIDIO (PERSISTENTE) ---
    public BigDouble PureIridium { get; private set; } = 0;
    
    public const float BASELINE_MAIN_LOOP_HOURS = 6.0f;

    [Header("=== MASTER LOOP PACING (SINGLE CLOCK) ===")]
    [Tooltip("Durata attiva equivalente attesa per l'intera campagna lineare P1 -> P6 (default 6.0 ore). Riduce o dilata uniformemente produzione, crescita emettitori, voli sonde e iridio passivo mantenendo invariati costi, bottleneck e traguardi.")]
    [Range(0.25f, 48.0f)]
    public float mainLoopTimeExpectedHours = BASELINE_MAIN_LOOP_HOURS;

    /// <summary> Fattore di velocità temporale rispetto alla baseline di 6.0 ore (es. 3h -> 2.0x velocità; 12h -> 0.5x). </summary>
    public float MainLoopTempoScale => BASELINE_MAIN_LOOP_HOURS / Mathf.Max(0.25f, mainLoopTimeExpectedHours);

    /// <summary> Fattore di scala delle durate rispetto alla baseline di 6.0 ore (es. 3h -> 0.5x durata; 12h -> 2.0x). </summary>
    public float MainLoopDurationScale => Mathf.Max(0.25f, mainLoopTimeExpectedHours) / BASELINE_MAIN_LOOP_HOURS;

    /// <summary> Moltiplicatore effettivo complessivo applicato alla durata di volo delle sonde (combina parametro unico e scalar fine). </summary>
    public float GetEffectiveProbeDurationMultiplier()
    {
        float baseGlobal = globalProbeDurationMultiplier > 0f ? globalProbeDurationMultiplier : 1.0f;
        return baseGlobal * MainLoopDurationScale;
    }

    [Header("=== MASTER BALANCING & LIVE TUNING (Inspector Global Scalars) ===")]
    [Tooltip("Moltiplicatore globale a tutti i costi delle ricerche. (1.0 = standard, 0.5 = costi dimezzati).")]
    [Range(0.001f, 10f)]
    public float globalResearchCostMultiplier = 1.0f;

    [Tooltip("Moltiplicatore al tasso di incremento (pendenza esponenziale) dei costi delle ricerche. (1.0 = standard, 0.8 = curva più morbida, 1.2 = progressione più ripida).")]
    [Range(0.1f, 3.0f)]
    public float globalResearchGrowthRateMultiplier = 1.0f;

    [Tooltip("Moltiplicatore globale alla durata dei voli di tutte le sonde. (1.0 = standard, 0.1 = 10x più veloci per test rapidi).")]
    [Range(0.001f, 10f)]
    public float globalProbeDurationMultiplier = 1.0f;

    [Tooltip("Moltiplicatore globale al costo energetico di lancio delle sonde. (1.0 = standard, 0.5 = metà costo).")]
    [Range(0.001f, 10f)]
    public float globalProbeCostMultiplier = 1.0f;

    [Tooltip("Moltiplicatore globale a tutte le entrate di Iridio (rendita passiva settori, ricompense sonde, asteroidi).")]
    [Range(0.01f, 100f)]
    public float globalIridiumYieldMultiplier = 1.0f;

    [Tooltip("Moltiplicatore globale ai requisiti di valore/energia per completare e sbloccare i pianeti.")]
    [Range(0.001f, 10f)]
    public float globalPlanetRequirementMultiplier = 1.0f;

    [Tooltip("Moltiplicatore globale alla produzione complessiva di energia a terra.")]
    [Range(0.01f, 100f)]
    public float globalEnergyProductionMultiplier = 1.0f;

    [Header("--- BILANCIAMENTO BASE ---")]
    public BigDouble baseEmissionPerUnit = 0.01; 
    public BigDouble BaseEmissionPerUnit => baseEmissionPerUnit;

    public BigDouble initialLogisticsCap = new BigDouble(7, -2); 
    public double baseMaxOfflineSeconds = 7200;

    private BigDouble _baseLogisticsCap = new BigDouble(7, -2);
    public BigDouble LogisticsCap => _baseLogisticsCap * MainLoopTempoScale;
    public double MaxOfflineSeconds { get; private set; }
    public int EmitterCap { get; private set; } = 1; 

    public BigDouble ResearchMultiplier { get; set; } = 1;
    public BigDouble LogisticsResearchBonus { get; set; } = 0;
    public BigDouble LogisticsMultiplier { get; set; } = 1; 
    public BigDouble StorageResearchBonus { get; set; } = 0; 
    public int EmitterCapResearchBonus { get; set; } = 0; 
    
    public float ClickPowerResearchBonus { get; set; } = 0.0f; 

    public double BaseAutoGrowthSpeed = 0.5; 
    public double EmitterSpeedResearchBonus { get; set; } = 0; 
    public float CoolingResearchBonus { get; set; } = 0f;
    public float StationCoolingBonus { get; set; } = 0f;

    [Header("--- TERMODINAMICA DELLA RETE ENERGETICA (0.0 .. 1.0) ---")]
    [Range(0f, 1f)]
    [SerializeField] private float currentTemperature = 0f;
    public float CurrentTemperature => currentTemperature;

    /// <summary>
    /// Tasso netto di variazione termica istantaneo (Q_in - Q_out).
    /// > 0: riscaldamento in corso; < 0: raffreddamento in corso; = 0: equilibrio.
    /// </summary>
    public float NetThermalRate { get; private set; } = 0f;

    [Tooltip("Dissipazione termica naturale passiva verso lo spazio (circa 8-10 min per raffreddare da 1 a 0).")]
    public float baseNaturalDissipation = 0.0020f;

    [Tooltip("Coefficiente di accumulo calore relativo al sovraccarico rispetto alla Logistica (8-10 min a +100% per fusione).")]
    public float bottleneckHeatCoefficient = 0.0040f;

    [Tooltip("Efficienza termica minima quando il pianeta è al massimo surriscaldamento T = +1.0 (default 0.05 = 5%).")]
    [Range(0.01f, 0.20f)]
    public float minThermalEfficiency = 0.05f;

    public bool IsMeltdownActive { get; private set; } = false;

    public float ThermalEfficiency
    {
        get
        {
            // La temperatura varia da 0.0 (100% efficienza nominale) a 1.0 (5% efficienza minima).
            // L'efficienza non può mai superare il 100% (1.0).
            float clampedT = Mathf.Clamp01(currentTemperature);
            return Mathf.Lerp(1.0f, minThermalEfficiency, clampedT);
        }
    } 
    
    public double EmitterAutoGrowthSpeed 
    {
        get 
        {
            double theoryGrowthBonus = DroneManager.Instance != null ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.EmitterGrowthSpeed) : 0;
            return (BaseAutoGrowthSpeed + EmitterSpeedResearchBonus) * (1.0 + theoryGrowthBonus) * MainLoopTempoScale;
        }
    }
    
    private double _emitterAccumulator = 0; 

    public BigDouble EarningsBonus => 1 + (ScientificNodes * nodesBonusPerUnit); 

    public BigDouble LastOfflineEarnings { get; private set; } = 0;
    public int LastOfflineEmittersGained { get; private set; } = 0; 
    public int LastOfflineIridiumGained { get; private set; } = 0;
    public TimeSpan LastOfflineTimeSpan { get; private set; }

    public void ClearLastOfflineEarnings()
    {
        LastOfflineEarnings = 0;
        LastOfflineEmittersGained = 0;
        LastOfflineIridiumGained = 0;
        LastOfflineTimeSpan = TimeSpan.Zero;
    }

    private float _uiRefreshTimer = 0f;
    private float _uiRefreshRate = 0.05f;

    public enum EnergyButtonState { Idle, RampingUp, HoldingMax, RampingDown, Cooldown }
    private EnergyButtonState _energyButtonState = EnergyButtonState.Idle;
    public EnergyButtonState CurrentEnergyButtonState => _energyButtonState;
    
    public float CurrentEnergyMultiplier { get; private set; } = 1.0f;
    
    public float EnergyButtonFillAmount { get; private set; } = 1f;
    private float _continuousHoldTime = 0.0f;
    private float _condenserCharge = 1.0f;
    private float _currentButtonHeatRate = 0.0f;
    private float _buttonThermalInertia = 0.0f;
    private float _buttonThermalInertiaDecaySpeed = 0.0f;

    public float CondenserCharge => _condenserCharge;
    public float CurrentButtonHeatRate => _currentButtonHeatRate;
    public float ButtonThermalInertia => _buttonThermalInertia;
    public float ContinuousHoldTime => _continuousHoldTime;

    public float SafeZoneDuration => Mathf.Max(0.1f, energyButton_RampUpDuration);
    public float OverdriveRampDuration => Mathf.Max(0.1f, energyButton_OverdriveRampDuration);
    public float TotalSafeHoldDuration => SafeZoneDuration + OverdriveRampDuration;

    public float SafeZoneProgress => Mathf.Clamp01(_continuousHoldTime / SafeZoneDuration);
    public bool IsInOverdrivePhase => _continuousHoldTime > SafeZoneDuration;
    public bool IsInThermalHazardPhase => _continuousHoldTime > TotalSafeHoldDuration;

    private float _energyButtonTimer = 0.0f;
    private float _timeSpentAtMax = 0.0f;
    private float _cooldownTimer = 0.0f;
    private float _rampDownStartMultiplier = 1.0f;
    private float _currentRampDownDuration = 0.0f;
    private float _fillAtRelease = 1f;
    private float _totalRecoveryTime = 1f;
    private List<ResearchSaveData> _cachedSavedResearches = new List<ResearchSaveData>();
    private List<ResearchSaveData> _cachedSavedSpaceships = new List<ResearchSaveData>();
    private SaveData _cachedSavedStationSnapshot = null;
    private string _lastProcessedOfflineTimeBinary = "";

    public string StoredLaunchSitePosition { get; set; } = "";
    public float StoredSunRotation { get; set; } = 0f;
    public double PendingOfflineSeconds { get; set; } = 0f;
    public bool IsFirstSession { get; set; } = true; 
    public bool IsIntroCompleted { get; set; } = false;
    public bool IsTutorialCompleted { get; set; } = false;
    public bool AreTutorialHintsEnabled { get; set; } = true;
    public bool TutContextAsteroid { get; set; } = false;
    public bool TutContextHangar { get; set; } = false;
    public bool TutContextBottleneck { get; set; } = false;
    public bool TutContextPlanet { get; set; } = false;
    public bool TutContextTheory { get; set; } = false;
    public bool TutContextInfoButtons { get; set; } = false;

    public int CurrentObjectiveIndex { get; set; } = 0;
    public List<string> CompletedObjectiveIds { get; private set; } = new List<string>();
    public List<string> ClaimedObjectiveIds { get; private set; } = new List<string>();
    public bool IsObjectiveTrackCompleted { get; set; } = false;

    private BigDouble _cachedFrameRawPassive;
    private int _cachedRawPassiveFrame = -1;

    public void InvalidateProductionCache()
    {
        _cachedRawPassiveFrame = -1;
    }

    public BigDouble RawPassiveProduction
    {
        get
        {
            int frame = Time.frameCount;
            if (_cachedRawPassiveFrame == frame)
            {
                return _cachedFrameRawPassive * MainLoopTempoScale;
            }

            BigDouble baseProd = EmitterCount * BaseEmissionPerUnit;
            BigDouble planetMultiplier = PlanetManager.Instance?.GetCurrentPlanetData()?.productionMultiplier ?? 1;
            double theoryIncomeBonus = DroneManager.Instance != null ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.GlobalIncome) : 0;
            double stationLabBonus = StationBonuses.Instance != null ? StationBonuses.Instance.GetEnergyProductionMultiplier() : 1.0;
            float energyScalar = globalEnergyProductionMultiplier > 0 ? globalEnergyProductionMultiplier : 1.0f;
            BigDouble finalMultiplier = ResearchMultiplier * EarningsBonus * planetMultiplier * (1.0 + theoryIncomeBonus) * stationLabBonus * energyScalar;
            _cachedFrameRawPassive = baseProd * finalMultiplier;
            _cachedRawPassiveFrame = frame;
            return _cachedFrameRawPassive * MainLoopTempoScale;
        }
    }

    public BigDouble EffectiveLogisticsCap
    {
        get
        {
            return LogisticsCap * CurrentEnergyMultiplier;
        }
    }

    public BigDouble EffectiveIncomePerSec
    {
        get
        {
            // Riconciliazione logica: il flusso energetico è limitato dalla capacità logistica,
            // che viene temporaneamente espansa (overclockata) durante la tenuta dell'Energy Button,
            // e modulata dall'efficienza termica della rete (0.05x .. 1.0x).
            BigDouble throughput = BigDouble.Min(PotentialProductionWithButton, EffectiveLogisticsCap);
            return throughput * ThermalEfficiency;
        }
    }

    public BigDouble EffectiveStableIncomePerSec
    {
        get
        {
            BigDouble throughput = BigDouble.Min(RawPassiveProduction, LogisticsCap);
            return throughput * ThermalEfficiency;
        }
    }

    /// <summary>
    /// Produzione stabile nominale strutturale (indipendente da penalità termica e MainLoopTempoScale),
    /// usata per il calcolo invariante dell'Energy Production Value.
    /// </summary>
    public BigDouble NominalStableIncomePerSec
    {
        get
        {
            float scale = MainLoopTempoScale;
            BigDouble throughput = BigDouble.Min(RawPassiveProduction, LogisticsCap);
            return scale > 0f ? (throughput / scale) : throughput;
        }
    }

    public BigDouble PotentialProductionWithButton
    {
        get
        {
            return RawPassiveProduction * CurrentEnergyMultiplier;
        }
    }

    public BigDouble RawProductionRate => PotentialProductionWithButton;
    public double GetTapEfficiencyTheoryBonus()
    {
        return DroneManager.Instance != null ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.TapEfficiency) : 0.0;
    }

    public float GetTapHeatReductionFactor()
    {
        double bonus = GetTapEfficiencyTheoryBonus();
        return bonus > 0.0 ? (float)(1.0 / (1.0 + bonus)) : 1.0f;
    }

    public float SafeZoneMaxMultiplier => (energyButton_MaxMultiplier + ClickPowerResearchBonus) * (1.0f + (float)GetTapEfficiencyTheoryBonus());
    public float EffectiveOverdriveMaxMultiplier => SafeZoneMaxMultiplier * (1.0f + energyButton_OverdriveBonus);
    public float EffectiveMaxMultiplier => EffectiveOverdriveMaxMultiplier;

    private void Awake()
    {
        if (Instance == null) 
        { 
            Instance = this; 
            DontDestroyOnLoad(transform.root.gameObject);
            InitializeGameState();
            PreloadSaveDataInAwake();
        }
        else 
        { 
            Destroy(transform.root.gameObject); 
            return; 
        }
        
        QualitySettings.vSyncCount = 0; 
        QualityManager.ApplyCurrentSettings(); 
    }

    public void SetUIRefreshRate(float rate)
    {
        _uiRefreshRate = Mathf.Max(0.01f, rate);
    }

    private bool _hasLoadedData = false;
    private bool _isApplicationQuitting = false;
    private bool _isGameFullyLoaded = false;
    private SaveData _pendingQuantumStationRestore = null;
    public bool IsGameFullyLoaded => _isGameFullyLoaded;

    private void PreloadSaveDataInAwake()
    {
        SaveData data = SaveManager.Load();
        if (data != null)
        {
            _hasLoadedData = true;
            IsFirstSession = data.isFirstSession;
            IsIntroCompleted = data.isIntroCompleted;
            IsTutorialCompleted = data.isTutorialCompleted;
            AreTutorialHintsEnabled = data.areTutorialHintsEnabled;
            TutContextAsteroid = data.tutContextAsteroid;
            TutContextHangar = data.tutContextHangar;
            TutContextBottleneck = data.tutContextBottleneck;
            TutContextPlanet = data.tutContextPlanet;
            TutContextTheory = data.tutContextTheory;
            TutContextInfoButtons = data.tutContextInfoButtons;
            LoadObjectiveProgressFromSaveData(data);

            if (!string.IsNullOrEmpty(data.currentEnergy)) CurrentEnergy = BigDouble.Parse(data.currentEnergy);
            if (!string.IsNullOrEmpty(data.lifetimeEarnings)) LifetimeEarnings = BigDouble.Parse(data.lifetimeEarnings);
            if (!string.IsNullOrEmpty(data.totalLifetimeEarnings)) TotalLifetimeEarnings = BigDouble.Parse(data.totalLifetimeEarnings);
            else TotalLifetimeEarnings = LifetimeEarnings;
            AsteroidsDestroyed = data.asteroidsDestroyed;
            ProbesSent = data.probesSent;
            EmitterCount = data.emitterCount;

            if (!string.IsNullOrEmpty(data.scientificNodes)) ScientificNodes = BigDouble.Parse(data.scientificNodes);
            if (!string.IsNullOrEmpty(data.pureIridium)) PureIridium = BigDouble.Parse(data.pureIridium);
            if (!string.IsNullOrEmpty(data.quantumManipulators)) QuantumManipulators = BigDouble.Parse(data.quantumManipulators);

            if (EmitterCount > 0 || LifetimeEarnings > 0 || IsIntroCompleted || IsTutorialCompleted)
            {
                IsFirstSession = false;
                IsIntroCompleted = true;
                IsTutorialCompleted = true;
            }
        }
        else
        {
            _hasLoadedData = true;
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (!_isApplicationQuitting)
        {
            SaveGame();
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        targetResearchManager = FindFirstObjectByType<ResearchManager>();
        if (targetResearchManager != null && _cachedSavedResearches != null && _cachedSavedResearches.Count > 0)
        {
            try
            {
                targetResearchManager.LoadResearchLevels(_cachedSavedResearches);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.OnSceneLoaded] Errore ripristino ricerche: {e.Message}");
            }
        }

        spaceshipManager = FindFirstObjectByType<SpaceshipManager>();
        if (spaceshipManager != null && _cachedSavedSpaceships != null && _cachedSavedSpaceships.Count > 0)
        {
            try
            {
                spaceshipManager.LoadFleetLevels(_cachedSavedSpaceships);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.OnSceneLoaded] Errore ripristino flotta: {e.Message}");
            }
        }
        
        planetVisuals = FindFirstObjectByType<PlanetPopulationVisuals>();

        if (_pendingQuantumStationRestore != null)
        {
            RestorePermanentStationStateForCurrentPlanet(clearPendingRestore: true);
        }
        else if (_isGameFullyLoaded && !SaveManager.SaveFileExists())
        {
            // Post hard-reset: garantisce che eventuali override di scena (es. Dock/Level_1) siano spenti
            InterplanetaryTransitManager.SyncBuiltStationVisuals();
        }
        
        OnEconomyUpdated?.Invoke();
    }

    private void RestorePermanentStationStateForCurrentPlanet(bool clearPendingRestore)
    {
        if (_pendingQuantumStationRestore != null && OrbitalStationManager.Instance != null)
        {
            OrbitalStationManager.Instance.LoadData(_pendingQuantumStationRestore);
        }
        if (StationBonuses.Instance != null)
        {
            StationBonuses.Instance.ApplyAllBonuses();
        }
        if (DroneManager.Instance != null)
        {
            DroneManager.Instance.SyncMaxActiveTheories();
        }
        if (InterplanetaryTransitManager.Instance != null)
        {
            InterplanetaryTransitManager.Instance.RefreshPlanetIdentifiersFromPlanetManager();
            InterplanetaryTransitManager.Instance.SyncCurrentPlanetVisualsInScene();
        }
        InterplanetaryTransitManager.SyncBuiltStationVisuals();

        if (clearPendingRestore)
        {
            _pendingQuantumStationRestore = null;
        }
    }

    private void Start()
    {
        if (activeTheme != null) ThemedUIElement.SetGlobalTheme(activeTheme);
        
        if (targetResearchManager == null) targetResearchManager = ResearchManager.Instance;
        if (spaceshipManager == null) spaceshipManager = SpaceshipManager.Instance;

        LoadGame(); 
        StartCoroutine(AutoSaveRoutine());
    }

    private void Update()
    {
        UpdateEnergyButtonState();
        UpdateThermalDynamics(Time.deltaTime);

        BigDouble income = EffectiveIncomePerSec;
        if (income > 0)
        {
            BigDouble amount = income * Time.deltaTime;
            CurrentEnergy += amount;
            LifetimeEarnings += amount;
            TotalLifetimeEarnings += amount;

            _uiRefreshTimer += Time.deltaTime;
            if (_uiRefreshTimer >= _uiRefreshRate)
            {
                OnEconomyUpdated?.Invoke(); 
                _uiRefreshTimer = 0f;
            }
        }

        double currentGrowthSpeed = EmitterAutoGrowthSpeed;

        if (currentGrowthSpeed > 0 && EmitterCount > 0 && EmitterCount < EmitterCap)
        {
            _emitterAccumulator += currentGrowthSpeed * Time.deltaTime;
            if (_emitterAccumulator >= 1.0)
            {
                int toAdd = (int)_emitterAccumulator; 
                int spaceLeft = EmitterCap - EmitterCount;
                int actualAdd = Mathf.Min(toAdd, spaceLeft);
                _emitterAccumulator -= actualAdd;                                                                                                               
                if (actualAdd < toAdd) _emitterAccumulator = 0;

                if (actualAdd > 0)
                {
                    EmitterCount += actualAdd;
                    RecalculateCaps();
                    OnEconomyUpdated?.Invoke();
                }
            }
        }

        // Nota: La rendita da Iridio è ora gestita a spedizioni periodiche da DroneManager.UpdateColonies
    }

    private void UpdateEnergyButtonState()
    {
        UpdateEnergyButtonState(Time.deltaTime);
    }

    private void UpdateEnergyButtonState(float deltaTime)
    {
        float safeMax = SafeZoneMaxMultiplier;
        float overdriveMax = EffectiveOverdriveMaxMultiplier;

        switch (_energyButtonState)
        {
            case EnergyButtonState.RampingUp:
            case EnergyButtonState.HoldingMax:
                _continuousHoldTime += deltaTime;

                if (_continuousHoldTime <= SafeZoneDuration)
                {
                    // FASE 1: SafeZone (1.0x -> SafeZoneMax)
                    // Curva quadratica ease-out per una risposta subito percettibile nei primi 1.5-3.0s
                    float progress = SafeZoneProgress;
                    float easedProgress = 1.0f - ((1.0f - progress) * (1.0f - progress));
                    float targetMultiplier = Mathf.Lerp(1.0f, safeMax, easedProgress);

                    float catchUpSpeed = Mathf.Max(1.0f, (safeMax - 1.0f) / SafeZoneDuration) * 2.5f;
                    CurrentEnergyMultiplier = CurrentEnergyMultiplier <= targetMultiplier
                        ? targetMultiplier
                        : Mathf.MoveTowards(CurrentEnergyMultiplier, targetMultiplier, catchUpSpeed * deltaTime);

                    // Dischetto blu si svuota da 1.0 a 0.0 in senso antiorario
                    _condenserCharge = 1.0f - progress;
                    EnergyButtonFillAmount = _condenserCharge;

                    // Calore zero nella SafeZone
                    _currentButtonHeatRate = 0f;
                    _energyButtonState = EnergyButtonState.RampingUp;
                }
                else if (_continuousHoldTime <= TotalSafeHoldDuration)
                {
                    // FASE 2: Finestra Overdrive (+15%)
                    // Il dischetto è tutto rosso (fillAmount = 0) e lampeggia
                    _condenserCharge = 0f;
                    EnergyButtonFillAmount = 0f;

                    // Il moltiplicatore sale dal SafeZoneMax al picco OverdriveMax (+15%)
                    float overdriveSpeed = (overdriveMax - safeMax) / OverdriveRampDuration;
                    CurrentEnergyMultiplier = Mathf.MoveTowards(CurrentEnergyMultiplier, overdriveMax, overdriveSpeed * deltaTime);

                    // Ancora ZERO calore durante la finestra del +15%
                    _currentButtonHeatRate = 0f;
                    _energyButtonState = EnergyButtonState.HoldingMax;
                }
                else
                {
                    // FASE 3: Calore Esponenziale (Opzione A)
                    // Il moltiplicatore si blocca stabilmente al tetto massimo (Max + 15%)
                    CurrentEnergyMultiplier = overdriveMax;
                    _condenserCharge = 0f;
                    EnergyButtonFillAmount = 0f;
                    _energyButtonState = EnergyButtonState.HoldingMax;

                    // La temperatura sale esponenzialmente (attenuata da eventuali teorie TapEfficiency)
                    float heatTime = _continuousHoldTime - TotalSafeHoldDuration;
                    float heatRatio = Mathf.Clamp01(heatTime / Mathf.Max(0.1f, energyButton_HeatSpikeDuration));
                    _currentButtonHeatRate = energyButton_MaxHeatBurst * Mathf.Pow(heatRatio, 3f) * GetTapHeatReductionFactor();
                }

                // Stacco di sicurezza se si supera il tempo totale massimo continuo
                if (_continuousHoldTime >= energyButton_MaxTotalHoldDuration)
                {
                    OnEnergyButtonRelease();
                }
                break;

            case EnergyButtonState.RampingDown:
                _energyButtonTimer += deltaTime;

                // Ricarica progressiva del dischetto verso 1.0
                _condenserCharge = Mathf.MoveTowards(_condenserCharge, 1.0f, (deltaTime / Mathf.Max(0.1f, energyButton_CondenserRechargeDuration)));
                EnergyButtonFillAmount = _condenserCharge;

                if (_currentRampDownDuration > 0) {
                    float normalizedTime = _energyButtonTimer / _currentRampDownDuration;
                    CurrentEnergyMultiplier = Mathf.Lerp(_rampDownStartMultiplier, 1.0f, normalizedTime);
                } else { 
                    CurrentEnergyMultiplier = 1.0f; 
                }

                if (_energyButtonTimer >= _currentRampDownDuration) {
                    CurrentEnergyMultiplier = 1.0f;
                    _energyButtonState = EnergyButtonState.Cooldown;
                    _cooldownTimer = _timeSpentAtMax * energyButton_CooldownMultiplier;
                    _timeSpentAtMax = 0; 
                    _energyButtonTimer = 0;
                }
                break;

            case EnergyButtonState.Cooldown:
                _cooldownTimer -= deltaTime;

                // Continua a ricaricare il dischetto verso 1.0
                _condenserCharge = Mathf.MoveTowards(_condenserCharge, 1.0f, (deltaTime / Mathf.Max(0.1f, energyButton_CondenserRechargeDuration)));
                EnergyButtonFillAmount = _condenserCharge;

                if (_cooldownTimer <= 0 && _condenserCharge >= 0.999f) {
                    _energyButtonState = EnergyButtonState.Idle;
                    _condenserCharge = 1.0f;
                    EnergyButtonFillAmount = 1f; 
                }
                break;

            case EnergyButtonState.Idle:
                // Se era rimasto parzialmente scarico, finisce di ricaricarsi al 100%
                if (_condenserCharge < 1.0f)
                {
                    _condenserCharge = Mathf.MoveTowards(_condenserCharge, 1.0f, (deltaTime / Mathf.Max(0.1f, energyButton_CondenserRechargeDuration)));
                    EnergyButtonFillAmount = _condenserCharge;
                }
                else
                {
                    _condenserCharge = 1.0f;
                    EnergyButtonFillAmount = 1f;
                }
                break;
        }
    }

    private void UpdateHoldHeatDynamics()
    {
        // Gestito direttamente all'interno di UpdateEnergyButtonState in base a TotalSafeHoldDuration
    }

    /// <summary>
    /// Raffreddamento criogenico istantaneo (es. ricompensa obiettivo iniziale):
    /// azzera temperatura, inerzia del pulsante ed eventuale stato di protezione termica.
    /// </summary>
    public void CoolDownTemperatureInstant()
    {
        float prevTemp = currentTemperature;
        currentTemperature = 0f;
        _buttonThermalInertia = 0f;
        _buttonThermalInertiaDecaySpeed = 0f;
        _currentButtonHeatRate = 0f;

        if (!Mathf.Approximately(prevTemp, 0f))
        {
            OnTemperatureChanged?.Invoke(0f);
        }

        if (IsMeltdownActive)
        {
            IsMeltdownActive = false;
            OnMeltdownResolved?.Invoke();
        }

        OnEconomyUpdated?.Invoke();
    }

    private void UpdateThermalDynamics(float deltaTime)
    {
        if (deltaTime <= 0f) return;

        // 1. Calcolo Calore Generato (Q_in)
        // A) Calore Passivo da Sovraccarico continuo rispetto alla Logistica:
        // Scalato per ThermalEfficiency: quando la rete si surriscalda e l'efficienza cala,
        // anche la generazione di calore si riduce, permettendo alla dissipazione di raffreddare autonomamente la rete.
        double overloadRatio = 0.0;
        if (RawPassiveProduction > LogisticsCap && LogisticsCap > 0)
        {
            overloadRatio = Math.Min(5.0, (RawPassiveProduction / LogisticsCap).ToDouble() - 1.0);
        }
        float qPassiveIn = (float)(overloadRatio * bottleneckHeatCoefficient) * ThermalEfficiency;

        // B) Calore Attivo generato da Energy Button (dopo SafeZone + 15%) + Inerzia Termica al rilascio:
        float qButtonIn = _currentButtonHeatRate;
        if (_buttonThermalInertia > 0f)
        {
            qButtonIn += _buttonThermalInertia;
            _buttonThermalInertia = Mathf.MoveTowards(_buttonThermalInertia, 0f, _buttonThermalInertiaDecaySpeed * deltaTime);
        }

        float qIn = qPassiveIn + qButtonIn;

        // 2. Calcolo Dissipazione Termica (Q_out)
        double theoryCoolingBonus = DroneManager.Instance != null ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.CoolingDissipationBonus) : 0;
        float condenserCooling = StationBonuses.Instance != null ? StationBonuses.Instance.GetCondenserCoolingBonus() : 0f;
        float qOut = (baseNaturalDissipation + CoolingResearchBonus + StationCoolingBonus + condenserCooling) * (float)(1.0 + theoryCoolingBonus);

        // Bilancio termico netto per le frecce di tendenza UI
        NetThermalRate = qIn - qOut;

        // 3. Variazione Temperatura (Intervallo rigoroso 0.0 .. 1.0)
        float previousTemp = currentTemperature;

        if (qIn > qOut)
        {
            // Riscaldamento verso +1.0
            float heatSpeed = qIn - qOut;
            currentTemperature = Mathf.MoveTowards(currentTemperature, 1.0f, heatSpeed * deltaTime);
        }
        else
        {
            // Raffreddamento naturale & radiatori verso 0.0 (Nominale 100%)
            float coolSpeed = qOut - qIn;
            currentTemperature = Mathf.MoveTowards(currentTemperature, 0f, coolSpeed * deltaTime);
        }

        currentTemperature = Mathf.Clamp01(currentTemperature);

        if (!Mathf.Approximately(previousTemp, currentTemperature))
        {
            OnTemperatureChanged?.Invoke(currentTemperature);
        }

        // 4. Gestione Protezione Termica a T = +1.0 (Nessun reset quantistico, solo throttling al minimo impostato es. 5%)
        if (currentTemperature >= 0.999f)
        {
            if (!IsMeltdownActive)
            {
                IsMeltdownActive = true;
                OnMeltdownStarted?.Invoke();
            }
        }
        else
        {
            if (IsMeltdownActive)
            {
                IsMeltdownActive = false;
                OnMeltdownResolved?.Invoke();
            }
        }
    }

    public BigDouble CalculatePotentialNodes()
    {
        if (LifetimeEarnings < prestigeDivisor) return 0;
        BigDouble normalizedEarnings = LifetimeEarnings / prestigeDivisor;
        BigDouble nodes = BigDouble.Pow(normalizedEarnings, prestigePower);
        
        // --- APPLICAZIONE BONUS TEORIA ---
        double theoryNodeBonus = DroneManager.Instance != null ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.ScientificNodesGain) : 0;
        nodes *= (1.0 + theoryNodeBonus);

        return BigDouble.Floor(nodes);        
    }

    public int GetCurrentPlanetMaxCapacity()
    {
        PlanetData currentPlanet = PlanetManager.Instance != null ? PlanetManager.Instance.GetCurrentPlanetData() : null;
        return currentPlanet != null ? currentPlanet.GetEffectiveMaxCapacity() : 0;
    }

    public void RecalculateCaps()
    {
        InvalidateProductionCache();
        double theoryStorageBonus = DroneManager.Instance != null ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.StorageCapacity) : 0;
        
        BigDouble planetMultiplier = PlanetManager.Instance?.GetCurrentPlanetData()?.productionMultiplier ?? 1;
        BigDouble baseLogistics = initialLogisticsCap + (LogisticsLevel * 5) + LogisticsResearchBonus;
        
        double theoryLogisticsBonus = DroneManager.Instance != null ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.LogisticsCap) : 0;
        double stationLogisticsMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetLogisticsMultiplier() : 1.0;
        _baseLogisticsCap = baseLogistics * LogisticsMultiplier * planetMultiplier * (1.0 + theoryLogisticsBonus) * stationLogisticsMult;

        double researchSeconds = StorageResearchBonus.ToDouble() * 1800;
        double condenserBonus = StationBonuses.Instance != null ? StationBonuses.Instance.GetCondenserOfflineMultiplier() : 1.0;
        MaxOfflineSeconds = (baseMaxOfflineSeconds + researchSeconds) * (1.0 + theoryStorageBonus) * condenserBonus; 
        
        // Opzione A: EmitterCap determinato dalle ricerche EmitterMaxCap e scalato da eventuali teorie EmitterCap
        double theoryCapBonus = DroneManager.Instance != null ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.EmitterCap) : 0.0;
        double rawCap = (1.0 + EmitterCapResearchBonus) * (1.0 + theoryCapBonus);
        EmitterCap = rawCap >= int.MaxValue ? int.MaxValue : Mathf.Max(1, (int)Math.Round(rawCap));
        if (_isGameFullyLoaded && EmitterCount > EmitterCap) EmitterCount = EmitterCap;
    }

    public void UpdateCapsFromResearch() 
    { 
        RecalculateCaps(); 
        OnEconomyUpdated?.Invoke(); 
    }

    /// <summary>
    /// Il Reset Quantistico è sbloccato esclusivamente dopo il completamento del sesto/ultimo pianeta (Endgame).
    /// La campagna P1 -> P6 non deve mai richiedere né consentire il Reset Quantistico.
    /// </summary>
    public bool IsQuantumResetUnlocked()
    {
        return PlanetManager.Instance != null && PlanetManager.Instance.IsEndgameReached();
    }

    public void PerformQuantumReset()
    {
        if (!IsQuantumResetUnlocked())
        {
            Debug.Log("[GameManager] Reset Quantistico bloccato: disponibile solo al completamento del sesto pianeta (Endgame).");
            return;
        }

        BigDouble nodesToGain = CalculatePotentialNodes();
        if (nodesToGain <= 0) return;

        ScientificNodes += nodesToGain;
        Debug.Log($"[GameManager] Quantum Reset. Nodes gained: {nodesToGain}. New Total: {ScientificNodes}");

        // Preserva lo stato permanente delle strutture orbitali 3D (e cantieri attivi) prima del reload scena
        _pendingQuantumStationRestore = new SaveData();
        if (OrbitalStationManager.Instance != null)
        {
            OrbitalStationManager.Instance.SaveData(_pendingQuantumStationRestore);
        }

        var rewindEffect = FindFirstObjectByType<QuantumEffectManager>();
        
        if (rewindEffect != null)
        {
            rewindEffect.PlayRewindEffect(
                onTriggerFade: () => { StartFadeSequence(); },
                onAnimationComplete: () => { ExecuteResetAndLoad(); }
            );
        }
        else
        {
            StartFadeSequence();
            StartCoroutine(DelayedResetFallback(1.0f));
        }
    }

    private void StartFadeSequence()
    {
        string targetSceneName = SceneManager.GetActiveScene().name; 
        string loadingText = "RESET QUANTISTICO";
        Sprite loadingIcon = null;

        if (PlanetManager.Instance != null && PlanetManager.Instance.planets.Count > 0)
        {
            PlanetData firstPlanet = PlanetManager.Instance.planets[0];
            targetSceneName = firstPlanet.sceneName;
            loadingText = firstPlanet.planetName; 
            loadingIcon = firstPlanet.planetIcon; 
        }

        if (SceneFader.Instance != null)
        {
            SceneFader.Instance.SetLoadingInfo(loadingText, loadingIcon);
            SceneFader.Instance.FadeAndLoadScene(targetSceneName, null); 
        }
        else
        {
            SceneManager.LoadScene(targetSceneName);
        }
    }

    private void ExecuteResetAndLoad()
    {
        InitializeGameState(); 

        if (PlanetManager.Instance != null)
        {
            PlanetManager.Instance.currentPlanetIndex = 0;
            PlanetManager.Instance.isPreparingForLaunch = false;
            PlanetManager.Instance.isTraveling = false;
            PlanetManager.Instance.launchPreparationProgress = 0;
            PlanetManager.Instance.lockedLaunchRequirement = 0;
            PlanetManager.Instance.currentLockedDuration = 0;
            PlanetManager.Instance.pendingLanding = false; 
            PlanetManager.Instance.NotifyPlanetChanged();
        }

        if (planetVisuals != null) planetVisuals.ResetVisuals();

        ResearchManager rm = ResearchManager.Instance != null ? ResearchManager.Instance : (targetResearchManager != null ? targetResearchManager : FindFirstObjectByType<ResearchManager>());
        if (rm != null)
        {
            targetResearchManager = rm;
            if (rm.allResearches != null)
            {
                foreach(var res in rm.allResearches)
                    if (res != null) res.currentLevel = 0;
            }
            rm.RecalculateAllResearches();
        }
        _cachedSavedResearches.Clear();

        SpaceshipManager sm = SpaceshipManager.Instance != null ? SpaceshipManager.Instance : (spaceshipManager != null ? spaceshipManager : FindFirstObjectByType<SpaceshipManager>());
        if (sm != null)
        {
            spaceshipManager = sm;
            if (sm.fleet != null)
            {
                foreach(var ship in sm.fleet)
                {
                    if (ship != null && (ship.info == null || ship.info.currencyType != SpaceshipCurrency.PureIridium))
                        ship.currentLevel = 0;
                }
            }
        }

        RestorePermanentStationStateForCurrentPlanet(clearPendingRestore: false);
        if (DroneManager.Instance != null)
        {
            DroneManager.Instance.RecalculateUnlockedTheorySlotsOnReset();
        }

        SaveGame(); 
        OnEconomyUpdated?.Invoke();
    }

    private IEnumerator DelayedResetFallback(float delay)
    {
        yield return new WaitForSeconds(delay);
        ExecuteResetAndLoad();
    }

    public void PerformPlanetChangeReset()
    {
        InitializeGameState();
        _cachedSavedResearches.Clear();

        ResearchManager rmPlanet = ResearchManager.Instance != null ? ResearchManager.Instance : (targetResearchManager != null ? targetResearchManager : FindFirstObjectByType<ResearchManager>());
        if (rmPlanet != null)
        {
            targetResearchManager = rmPlanet;
            if (rmPlanet.allResearches != null)
            {
                foreach(var res in rmPlanet.allResearches)
                    if (res != null) res.currentLevel = 0;
            }
            rmPlanet.RecalculateAllResearches();
        }

        SpaceshipManager smPlanet = SpaceshipManager.Instance != null ? SpaceshipManager.Instance : (spaceshipManager != null ? spaceshipManager : FindFirstObjectByType<SpaceshipManager>());
        if (smPlanet != null)
        {
            spaceshipManager = smPlanet;
        }

        OnEconomyUpdated?.Invoke();
    }

    private void InitializeGameState()
    {
        CurrentEnergy = 0;
        LifetimeEarnings = 0;
        EmitterCount = 0; 
        LogisticsLevel = 0; 
        ResearchMultiplier = 1;
        LogisticsResearchBonus = 0;
        LogisticsMultiplier = 1; 
        StorageResearchBonus = 0;
        EmitterCapResearchBonus = 0;
        ClickPowerResearchBonus = 0;
        EmitterSpeedResearchBonus = 0; 
        CoolingResearchBonus = 0f;
        currentTemperature = 0f;
        IsMeltdownActive = false;
        _emitterAccumulator = 0;
        _continuousHoldTime = 0f;
        _condenserCharge = 1f;
        _currentButtonHeatRate = 0f;
        _buttonThermalInertia = 0f;
        _buttonThermalInertiaDecaySpeed = 0f;
        EnergyButtonFillAmount = 1f;
        
        LastOfflineEmittersGained = 0; 
        StoredLaunchSitePosition = ""; 
        StoredSunRotation = 0f; 

        if (baseEmissionPerUnit <= 0) baseEmissionPerUnit = 0.01;
        
        RecalculateCaps();
    }

    public void SaveGame()
    {
        if (!_hasLoadedData || !_isGameFullyLoaded)
        {
            Debug.LogWarning("[GameManager.SaveGame] Salvataggio ignorato: i dati non sono ancora stati completamente caricati o inizializzati.");
            return;
        }

        SaveData data = new SaveData();

        try
        {
            if (EmitterCount > 0 || LifetimeEarnings > 0 || IsIntroCompleted || IsTutorialCompleted)
            {
                IsFirstSession = false;
            }

            data.isFirstSession = IsFirstSession;
            data.isIntroCompleted = IsIntroCompleted;
            data.isTutorialCompleted = IsTutorialCompleted;
            data.areTutorialHintsEnabled = AreTutorialHintsEnabled;
            data.tutContextAsteroid = TutContextAsteroid;
            data.tutContextHangar = TutContextHangar;
            data.tutContextBottleneck = TutContextBottleneck;
            data.tutContextPlanet = TutContextPlanet;
            data.tutContextTheory = TutContextTheory;
            data.tutContextInfoButtons = TutContextInfoButtons;
            data.currentObjectiveIndex = CurrentObjectiveIndex;
            data.completedObjectiveIds = CompletedObjectiveIds != null ? new List<string>(CompletedObjectiveIds) : new List<string>();
            data.claimedObjectiveIds = ClaimedObjectiveIds != null ? new List<string>(ClaimedObjectiveIds) : new List<string>();
            data.isObjectiveTrackCompleted = IsObjectiveTrackCompleted;
            data.currentEnergy = CurrentEnergy.ToString();
            data.lifetimeEarnings = LifetimeEarnings.ToString();
            data.totalLifetimeEarnings = TotalLifetimeEarnings.ToString();
            data.asteroidsDestroyed = AsteroidsDestroyed;
            data.probesSent = ProbesSent;
            data.emitterCount = EmitterCount;
            data.logisticsLevel = LogisticsLevel;
            data.currentTemperature = currentTemperature;
            data.coolingResearchBonus = CoolingResearchBonus;
            data.lastSaveTime = DateTime.UtcNow.ToBinary().ToString(); 
            
            data.scientificNodes = ScientificNodes.ToString();
            data.pureIridium = PureIridium.ToString();
            data.quantumManipulators = QuantumManipulators.ToString();
            data.launchSitePosition = StoredLaunchSitePosition;

            if (PlanetSunRotator.Instance != null)
            {
                StoredSunRotation = PlanetSunRotator.Instance.GetCurrentYRotation();
            }
            data.sunRotationY = StoredSunRotation;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[GameManager.SaveGame] Errore serializzazione dati base: {e.Message}");
        }

        // --- PLANET MANAGER ---
        if (PlanetManager.Instance != null)
        {
            try
            {
                data.currentPlanetIndex = PlanetManager.Instance.currentPlanetIndex;
                data.isPreparingForLaunch = PlanetManager.Instance.isPreparingForLaunch;
                data.launchPreparationProgress = PlanetManager.Instance.launchPreparationProgress.ToString();
                data.lockedLaunchRequirement = PlanetManager.Instance.lockedLaunchRequirement.ToString();
                data.isTraveling = PlanetManager.Instance.isTraveling;
                data.travelStartTimeBinary = PlanetManager.Instance.travelStartTime.ToBinary().ToString();
                data.lockedTravelDuration = PlanetManager.Instance.currentLockedDuration;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.SaveGame] Errore salvataggio PlanetManager: {e.Message}");
            }
        }

        // --- VISUALS ---
        if (planetVisuals == null) planetVisuals = FindFirstObjectByType<PlanetPopulationVisuals>();
        if (planetVisuals != null)
        {
            try
            {
                data.cityLightPositions = planetVisuals.GetEncodedPositions();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.SaveGame] Errore salvataggio CityLights: {e.Message}");
            }
        }

        // --- RESEARCHES ---
        ResearchManager rmSave = ResearchManager.Instance != null ? ResearchManager.Instance : (targetResearchManager != null ? targetResearchManager : FindFirstObjectByType<ResearchManager>());
        if (rmSave != null) targetResearchManager = rmSave;
        if (rmSave != null && rmSave.allResearches != null && rmSave.allResearches.Count > 0)
        {
            try
            {
                foreach (var item in rmSave.allResearches)
                {
                    if (item != null && item.currentLevel > 0) 
                        data.researches.Add(new ResearchSaveData { id = item.id, level = item.currentLevel });
                }
                _cachedSavedResearches = new List<ResearchSaveData>(data.researches);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.SaveGame] Errore salvataggio Ricerche: {e.Message}");
            }
        }
        else if (_cachedSavedResearches != null && _cachedSavedResearches.Count > 0)
        {
            // Safeguard: se ResearchManager non è pronto o è stato distrutto durante la chiusura, preserva i dati salvati
            data.researches.AddRange(_cachedSavedResearches);
        }

        // --- SPACESHIPS ---
        SpaceshipManager smSave = SpaceshipManager.Instance != null ? SpaceshipManager.Instance : (spaceshipManager != null ? spaceshipManager : FindFirstObjectByType<SpaceshipManager>());
        if (smSave != null) spaceshipManager = smSave;
        if (smSave != null && smSave.fleet != null)
        {
            try
            {
                foreach (var item in smSave.fleet)
                {
                    if (item != null && item.info != null && item.currentLevel > 0)
                        data.spaceships.Add(new ResearchSaveData { id = item.info.id, level = item.currentLevel });
                }
                _cachedSavedSpaceships = new List<ResearchSaveData>(data.spaceships);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.SaveGame] Errore salvataggio Flotta: {e.Message}");
            }
        }
        else if (_cachedSavedSpaceships != null && _cachedSavedSpaceships.Count > 0)
        {
            // Safeguard: se SpaceshipManager non è pronto o è stato distrutto durante la chiusura, preserva i dati salvati
            data.spaceships.AddRange(_cachedSavedSpaceships);
        }

        // --- DRONE MANAGER ---
        if (DroneManager.Instance != null)
        {
            try
            {
                DroneManager.Instance.SaveData(data);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.SaveGame] Errore salvataggio Droni/Teorie: {e.Message}");
            }
        }

        // --- INTERPLANETARY TRANSIT ---
        if (InterplanetaryTransitManager.Instance != null)
        {
            try
            {
                InterplanetaryTransitManager.Instance.SaveData(data);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.SaveGame] Errore salvataggio InterplanetaryTransit: {e.Message}");
            }
        }

        // --- STATION BONUSES ---
        if (StationBonuses.Instance != null)
        {
            try
            {
                StationBonuses.Instance.SaveData(data);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.SaveGame] Errore salvataggio StationBonuses: {e.Message}");
            }
        }

        // --- ORBITAL STATION MANAGER ---
        OrbitalStationManager stationSave = OrbitalStationManager.ActiveInstance;
        if (stationSave == null && !_isApplicationQuitting)
        {
            stationSave = FindFirstObjectByType<OrbitalStationManager>();
        }

        if (stationSave != null)
        {
            try
            {
                stationSave.SaveData(data);
                CacheStationSnapshot(data);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.SaveGame] Errore salvataggio OrbitalStationManager: {e.Message}");
            }
        }
        else if (_cachedSavedStationSnapshot != null)
        {
            // Safeguard: se OrbitalStationManager è stato distrutto prima di SaveGame (es. uscita PlayMode/cambio scena), preserva lo stato stazione
            ApplyCachedStationSnapshot(data);
        }

        SaveManager.Save(data);
    }

    public void LoadGame()
    {
        SaveData data = SaveManager.Load();
        if (data == null) 
        {
            InitializeGameState();
            ScientificNodes = 0;
            QuantumManipulators = 0; 
            PureIridium = 0; 
            StoredSunRotation = 0f;
            StoredLaunchSitePosition = ""; 
            IsFirstSession = true; 
            _hasLoadedData = true;
            _isGameFullyLoaded = true;
            Debug.Log("<color=yellow>[GameManager]</color> Nessun salvataggio trovato: avviata nuova sessione.");
            return; 
        }

        _hasLoadedData = true;

        // --- CONTROLLO OFFLINE AL BOOT (Interplanetary Transit) ---
        try
        {
            InterplanetaryTransitManager.PerformBootCheck(data);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[GameManager.LoadGame] Errore durante PerformBootCheck: {e.Message}");
        }

        IsFirstSession = data.isFirstSession; 
        IsIntroCompleted = data.isIntroCompleted;
        IsTutorialCompleted = data.isTutorialCompleted;
        AreTutorialHintsEnabled = data.areTutorialHintsEnabled;
        TutContextAsteroid = data.tutContextAsteroid;
        TutContextHangar = data.tutContextHangar;
        TutContextBottleneck = data.tutContextBottleneck;
        TutContextPlanet = data.tutContextPlanet;
        TutContextTheory = data.tutContextTheory;
        TutContextInfoButtons = data.tutContextInfoButtons;
        LoadObjectiveProgressFromSaveData(data);

        if (!string.IsNullOrEmpty(data.currentEnergy)) CurrentEnergy = BigDouble.Parse(data.currentEnergy);
        if (!string.IsNullOrEmpty(data.lifetimeEarnings)) LifetimeEarnings = BigDouble.Parse(data.lifetimeEarnings);
        if (!string.IsNullOrEmpty(data.totalLifetimeEarnings)) TotalLifetimeEarnings = BigDouble.Parse(data.totalLifetimeEarnings);
        else TotalLifetimeEarnings = LifetimeEarnings;
        AsteroidsDestroyed = data.asteroidsDestroyed;
        ProbesSent = data.probesSent;

        EmitterCount = data.emitterCount; 
        
        if (EmitterCount > 0 || LifetimeEarnings > 0 || IsIntroCompleted || IsTutorialCompleted)
        {
            IsFirstSession = false;
            IsIntroCompleted = true;
            IsTutorialCompleted = true;
        }
        
        LogisticsLevel = data.logisticsLevel;
        currentTemperature = Mathf.Clamp01(data.currentTemperature);
        CoolingResearchBonus = data.coolingResearchBonus;

        ScientificNodes = !string.IsNullOrEmpty(data.scientificNodes) ? BigDouble.Parse(data.scientificNodes) : 0;
        PureIridium = !string.IsNullOrEmpty(data.pureIridium) ? BigDouble.Parse(data.pureIridium) : 0;
#pragma warning disable CS0618
        // Migrazione retrocompatibile salvataggi precedenti: unifica l'eventuale rawIridium in PureIridium
        if (!string.IsNullOrEmpty(data.rawIridium))
        {
            BigDouble legacyRaw = BigDouble.Parse(data.rawIridium);
            if (legacyRaw > 0)
            {
                PureIridium += legacyRaw;
            }
        }
#pragma warning restore CS0618
        QuantumManipulators = !string.IsNullOrEmpty(data.quantumManipulators) ? BigDouble.Parse(data.quantumManipulators) : 0;
        
        StoredSunRotation = data.sunRotationY;

        if (PlanetManager.Instance != null)
        {
            try
            {
                PlanetManager.Instance.SanitizePlanetList();
                int maxPlanetIdx = PlanetManager.Instance.planets != null && PlanetManager.Instance.planets.Count > 0
                    ? PlanetManager.Instance.planets.Count - 1
                    : 0;
                PlanetManager.Instance.currentPlanetIndex = Mathf.Clamp(data.currentPlanetIndex, 0, maxPlanetIdx);
                PlanetManager.Instance.isPreparingForLaunch = false;
                PlanetManager.Instance.launchPreparationProgress = 0;
                PlanetManager.Instance.lockedLaunchRequirement = 0;
                PlanetManager.Instance.isTraveling = false;
                PlanetManager.Instance.currentLockedDuration = 0;

                PlanetData savedPlanet = PlanetManager.Instance.GetCurrentPlanetData();
                if (savedPlanet != null)
                {
                    string currentSceneName = SceneManager.GetActiveScene().name;
                    bool hasInSceneTransit = InterplanetaryTransitManager.Instance != null || FindFirstObjectByType<PlanetGenerator>() != null;
                    if (!hasInSceneTransit && currentSceneName != savedPlanet.sceneName)
                    {
                        SceneManager.LoadScene(savedPlanet.sceneName);
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.LoadGame] Errore caricamento PlanetManager: {e.Message}");
            }
        }

        // --- RESEARCHES ---
        if (data.researches != null)
        {
            _cachedSavedResearches = new List<ResearchSaveData>(data.researches);
        }
        ResearchManager rmLoad = ResearchManager.Instance != null ? ResearchManager.Instance : (targetResearchManager != null ? targetResearchManager : FindFirstObjectByType<ResearchManager>());
        if (rmLoad != null)
        {
            targetResearchManager = rmLoad;
            try
            {
                rmLoad.LoadResearchLevels(data.researches);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.LoadGame] Errore caricamento Ricerche: {e.Message}");
            }
        }
        else
        {
            Debug.LogWarning("[GameManager.LoadGame] ResearchManager non trovato durante il caricamento!");
        }

        // --- SPACESHIPS ---
        if (data.spaceships != null)
        {
            _cachedSavedSpaceships = new List<ResearchSaveData>(data.spaceships);
        }
        SpaceshipManager smLoad = SpaceshipManager.Instance != null ? SpaceshipManager.Instance : (spaceshipManager != null ? spaceshipManager : FindFirstObjectByType<SpaceshipManager>());
        if (smLoad != null)
        {
            spaceshipManager = smLoad;
            try
            {
                smLoad.LoadFleetLevels(data.spaceships);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.LoadGame] Errore caricamento Flotta: {e.Message}");
            }
        }
        else
        {
            Debug.LogWarning("[GameManager.LoadGame] SpaceshipManager non trovato durante il caricamento!");
        }

        // --- VISUALS ---
        if (planetVisuals == null) planetVisuals = FindFirstObjectByType<PlanetPopulationVisuals>();
        if (planetVisuals != null && data.cityLightPositions != null && data.cityLightPositions.Count > 0)
        {
            try
            {
                planetVisuals.LoadEncodedPositions(data.cityLightPositions);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.LoadGame] Errore caricamento CityLights: {e.Message}");
            }
        }

        // --- ORBITAL STATION MANAGER (caricato prima di DroneManager per avere mod_astrolabe aggiornato) ---
        CacheStationSnapshot(data);
        if (OrbitalStationManager.Instance != null)
        {
            try
            {
                OrbitalStationManager.Instance.LoadData(data);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.LoadGame] Errore caricamento OrbitalStationManager: {e.Message}");
            }
        }

        if (StationBonuses.Instance != null)
        {
            try
            {
                StationBonuses.Instance.LoadData(data);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.LoadGame] Errore caricamento StationBonuses: {e.Message}");
            }
        }

        if (DroneManager.Instance != null)
        {
            try
            {
                DroneManager.Instance.LoadData(data);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.LoadGame] Errore caricamento Droni/Teorie: {e.Message}");
            }
        }

        if (InterplanetaryTransitManager.Instance != null)
        {
            try
            {
                InterplanetaryTransitManager.Instance.LoadData(data);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.LoadGame] Errore caricamento InterplanetaryTransit: {e.Message}");
            }
        }

        RecalculateCaps();
        _isGameFullyLoaded = true;
        if (EmitterCount > EmitterCap) EmitterCount = EmitterCap;

        if (InterplanetaryTransitManager.Instance != null &&
            !InterplanetaryTransitManager.Instance.InTransit &&
            PlanetManager.Instance != null &&
            PlanetManager.Instance.currentPlanetIndex > 0)
        {
            InterplanetaryTransitManager.Instance.SyncCurrentPlanetVisualsInScene();
        }

        if (planetVisuals != null)
        {
            try
            {
                planetVisuals.RefreshLights();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GameManager.LoadGame] Errore aggiornamento luci pianeta: {e.Message}");
            }
        }

        if (!string.IsNullOrEmpty(data.launchSitePosition))
            StoredLaunchSitePosition = data.launchSitePosition;
        else
            StoredLaunchSitePosition = "";

        if (!IsFirstSession && !string.IsNullOrEmpty(data.lastSaveTime))
        {
            HandleOfflineProgress(data.lastSaveTime);
            // Salva subito il timestamp aggiornato per sincronizzare il disco ed evitare
            // che OnApplicationPause(false) legga il vecchio timestamp all'avvio dell'activity Android
            SaveGame();
        }

        Debug.Log($"<color=green>[GameManager]</color> Partita caricata con successo! Emettitori={EmitterCount}, Energia={CurrentEnergy}, PrimaSessione={IsFirstSession}");

        OnEconomyUpdated?.Invoke();
    }
    
    private void HandleOfflineProgress(string lastSaveTimeStr)
    {
        LastOfflineEmittersGained = 0;
        LastOfflineIridiumGained = 0;

        if (string.IsNullOrEmpty(lastSaveTimeStr)) return;

        // Anti-exploit e prevenzione doppio accredito al resume di Android
        if (_lastProcessedOfflineTimeBinary == lastSaveTimeStr)
        {
            Debug.Log("[GameManager.HandleOfflineProgress] Salto progresso offline: già calcolato per questo timestamp.");
            return;
        }
        _lastProcessedOfflineTimeBinary = lastSaveTimeStr;

        DateTime lastSaveTime;
        try 
        {
            long binaryDate = long.Parse(lastSaveTimeStr);
            lastSaveTime = DateTime.FromBinary(binaryDate);
        }
        catch 
        {
            if (!DateTime.TryParse(lastSaveTimeStr, out lastSaveTime)) return;
        }

        TimeSpan timeAway = DateTime.UtcNow - lastSaveTime;
        if (timeAway.TotalSeconds < 0) 
        {
            timeAway = DateTime.Now - lastSaveTime;
            if (timeAway.TotalSeconds < 0)
            {
                Debug.LogWarning("[GameManager.HandleOfflineProgress] Timestamp futuro o orologio di sistema arretrato. Progresso offline impostato a 0s.");
                timeAway = TimeSpan.Zero;
            }
        }

        double secondsAway = Math.Max(0.0, timeAway.TotalSeconds);
        PendingOfflineSeconds = secondsAway;

        if (secondsAway > 1) 
        {
            // Rilassamento termico passivo offline (senza input del bottone)
            double overloadRatio = 0.0;
            if (RawPassiveProduction > LogisticsCap && LogisticsCap > 0)
                overloadRatio = Math.Min(3.0, (RawPassiveProduction / LogisticsCap).ToDouble() - 1.0);

            float qIn = (float)(overloadRatio * bottleneckHeatCoefficient);
            double theoryCoolingBonus = DroneManager.Instance != null ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.CoolingDissipationBonus) : 0;
            float condenserCooling = StationBonuses.Instance != null ? StationBonuses.Instance.GetCondenserCoolingBonus() : 0f;
            float qOut = (baseNaturalDissipation + CoolingResearchBonus + StationCoolingBonus + condenserCooling) * (float)(1.0 + theoryCoolingBonus);

            if (qIn > qOut)
            {
                // Si scalda ma non supera mai la soglia sicura offline di 0.80f (nessun meltdown offline)
                float maxOfflineTemp = 0.80f;
                currentTemperature = Mathf.Min(maxOfflineTemp, currentTemperature + (float)((qIn - qOut) * Math.Min(secondsAway, 1800.0)));
            }
            else
            {
                // Si raffredda gradualmente verso 0.0 (Nominale 100%)
                float coolDelta = (float)((qOut - qIn) * Math.Min(secondsAway, 3600.0));
                currentTemperature = Mathf.Max(0f, currentTemperature - coolDelta);
            }
            currentTemperature = Mathf.Clamp01(currentTemperature);

            double actualSeconds = Math.Min(secondsAway, MaxOfflineSeconds);

            // --- APPLICAZIONE BONUS TEORIA OFFLINE ---
            double theoryOfflineBonus = DroneManager.Instance != null ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.OfflineProduction) : 0;
            
            BigDouble actualEarnings = EffectiveStableIncomePerSec * actualSeconds * offlineProductionRatio * (1.0 + theoryOfflineBonus);

            if (actualEarnings > 0) 
            {
                CurrentEnergy += actualEarnings;
                LifetimeEarnings += actualEarnings;
                TotalLifetimeEarnings += actualEarnings;
                LastOfflineEarnings = actualEarnings;
            }

            // --- OFFLINE IRIDIUM PROGRESS DAI SETTORI COLONIZZATI ---
            if (DroneManager.Instance != null && DroneManager.Instance.sectorDatabase != null)
            {
                double pacedOfflineSeconds = actualSeconds * MainLoopTempoScale;
                int offlineIridium = DroneManager.Instance.ProcessOfflineColonies(pacedOfflineSeconds);
                if (offlineIridium > 0)
                {
                    LastOfflineIridiumGained = offlineIridium;
                    Debug.Log($"<color=cyan>[OfflineProgress]</color> Iridio da spedizioni coloniali accreditato: {offlineIridium}");
                }
            }

            double offlineGrowthSpeed = EmitterAutoGrowthSpeed;
            
            if (offlineGrowthSpeed > 0 && EmitterCount > 0 && EmitterCount < EmitterCap)
            {
                double rawGrowth = offlineGrowthSpeed * actualSeconds * offlineProductionRatio * (1.0 + theoryOfflineBonus);
                _emitterAccumulator += rawGrowth;
                int potentialGained = (int)_emitterAccumulator;

                if (potentialGained > 0)
                {
                    int spaceLeft = EmitterCap - EmitterCount;
                    int actualGained = Mathf.Min(potentialGained, spaceLeft);

                    if (actualGained > 0)
                    {
                        EmitterCount += actualGained;
                        RecalculateCaps();

                        LastOfflineEmittersGained = actualGained;

                        if (planetVisuals != null) planetVisuals.RefreshLights();
                    }
                    if (EmitterCount >= EmitterCap) _emitterAccumulator = 0;
                    else _emitterAccumulator -= actualGained;
                }
            }
            LastOfflineTimeSpan = timeAway;
            OnOfflineProductionCalculated?.Invoke();
        }
    }

    IEnumerator AutoSaveRoutine()
    {
        WaitForSeconds wait = new WaitForSeconds(autoSaveInterval);
        while (true)
        {
            yield return wait;
            SaveGame();
        }
    }
    
    private void OnApplicationQuit()
    {
        if (Instance != this) return;
        _isApplicationQuitting = true;
        SaveGame();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (Instance != this) return;
        if (!_hasLoadedData || !_isGameFullyLoaded) return;
        if (pauseStatus)
        {
            SaveGame();
        }
        else
        {
            // Quando l'app ritorna dal background (pausa), calcola l'evoluzione termica e i progressi offline
            SaveData data = SaveManager.Load();
            if (data != null && !string.IsNullOrEmpty(data.lastSaveTime))
            {
                HandleOfflineProgress(data.lastSaveTime);
                SaveGame(); // Aggiorna il timestamp per evitare doppi conteggi
                OnEconomyUpdated?.Invoke();
            }
        }
    }

    public void OnEnergyButtonPress()
    {
        if (_energyButtonState == EnergyButtonState.Idle || 
            _energyButtonState == EnergyButtonState.RampingDown || 
            _energyButtonState == EnergyButtonState.Cooldown) 
        {
            // Se il dischetto non è carico al 100%, sincronizziamo la durata di tenuta
            // in modo che il buffer rimanente corrisponda esattamente alla carica del condensatore
            _continuousHoldTime = (1.0f - _condenserCharge) * SafeZoneDuration;

            _energyButtonState = EnergyButtonState.RampingUp;
            _energyButtonTimer = 0f;
        }

        if (AudioManager.Instance != null && energyClickSound != null)
        {
            AudioManager.Instance.PlaySFX(energyClickSound, AudioManager.SFXCategory.EnergyTap, 1.0f, 0.05f);
        }

        if (IsFirstSession)
        {
            IsFirstSession = false;
            IsIntroCompleted = true;
            OnFirstInput?.Invoke();
        }

        if (EmitterCount == 0 && PlanetManager.Instance != null && !PlanetManager.Instance.pendingLanding)
        {
             AddInstantEmitters(1);
             SaveGame();
        }
    }

    public void OnEnergyButtonRelease()
    {
        if (_energyButtonState == EnergyButtonState.Idle || 
            _energyButtonState == EnergyButtonState.RampingDown || 
            _energyButtonState == EnergyButtonState.Cooldown) return;

        float maxMult = EffectiveMaxMultiplier;

        if (_energyButtonState == EnergyButtonState.RampingUp) {
            _rampDownStartMultiplier = CurrentEnergyMultiplier;
            float multiplierRatio = (_rampDownStartMultiplier - 1.0f) / Mathf.Max(0.01f, maxMult - 1.0f);
            _currentRampDownDuration = energyButton_RampDownDuration * multiplierRatio;
        }
        else if (_energyButtonState == EnergyButtonState.HoldingMax) {
            _rampDownStartMultiplier = maxMult;
            _currentRampDownDuration = energyButton_RampDownDuration;
        }

        // --- INERZIA TERMICA AL RILASCIO ---
        // Se il pulsante stava scaldando attivamente la rete (> 8s), il calore
        // non si azzera all'istante: continua a salire decelerando fino a un picco
        // prima che la dissipazione dei radiatori prenda il sopravvento.
        if (_currentButtonHeatRate > 0f)
        {
            _buttonThermalInertia = _currentButtonHeatRate * energyButton_InertiaTransferRatio;
            _buttonThermalInertiaDecaySpeed = _buttonThermalInertia / Mathf.Max(0.1f, energyButton_ThermalInertiaDuration);
            _currentButtonHeatRate = 0f;
        }
        else
        {
            _buttonThermalInertia = 0f;
            _buttonThermalInertiaDecaySpeed = 0f;
        }

        _continuousHoldTime = 0f;
        _fillAtRelease = EnergyButtonFillAmount;
        _totalRecoveryTime = _currentRampDownDuration + (_timeSpentAtMax * energyButton_CooldownMultiplier);

        _energyButtonState = EnergyButtonState.RampingDown;
        _energyButtonTimer = 0.0f;
    }

    public bool TrySpend(BigDouble amount)
    {
        if (amount < 0) return false;
        if (CurrentEnergy >= amount) { CurrentEnergy -= amount; return true; }
        return false;
    }

    public void ForceUIUpdate() { OnEconomyUpdated?.Invoke(); }

    public void AddInstantEmitters(int amount)
    {
        EmitterCount += amount;
        if (EmitterCount > EmitterCap) EmitterCount = EmitterCap; 
        RecalculateCaps();
        OnEconomyUpdated?.Invoke();
        if (planetVisuals != null) planetVisuals.RefreshLights();
    }

    public void AddEnergy(BigDouble amount)
    {
        CurrentEnergy += amount;
        LifetimeEarnings += amount; 
        TotalLifetimeEarnings += amount;
        OnEconomyUpdated?.Invoke();
        OnStatisticsUpdated?.Invoke();
    }

    public void AddPureIridium(BigDouble amount)
    {
        PureIridium += amount;
        SaveGame(); 
        OnEconomyUpdated?.Invoke();
    }
    
    public void AddQuantumManipulator(BigDouble amount)
    {
        QuantumManipulators += amount;
        SaveGame();
        OnEconomyUpdated?.Invoke();
    }

    public bool TrySpendPureIridium(BigDouble amount, bool saveImmediately = true)
    {
        if (PureIridium >= amount)
        {
            PureIridium -= amount;
            if (saveImmediately) SaveGame(); 
            OnEconomyUpdated?.Invoke();
            return true;
        }
        return false;
    }

    public void PerformFullHardReset()
    {
        _pendingQuantumStationRestore = null;
        SaveManager.DeleteSaveFile();
        
        ScientificNodes = 0; 
        QuantumManipulators = 0; 
        LifetimeEarnings = 0; 
        TotalLifetimeEarnings = 0;
        AsteroidsDestroyed = 0;
        ProbesSent = 0;
        CurrentEnergy = 0; 
        PureIridium = 0;  
        EmitterCount = 0; 
        LogisticsLevel = 0; 
        StoredLaunchSitePosition = "";
        StoredSunRotation = 0f;
        IsFirstSession = true; 
        IsIntroCompleted = false;
        IsTutorialCompleted = false;
        AreTutorialHintsEnabled = true;
        TutContextAsteroid = false;
        TutContextHangar = false;
        TutContextBottleneck = false;
        TutContextPlanet = false;
        TutContextTheory = false;
        TutContextInfoButtons = false;
        CurrentObjectiveIndex = 0;
        CompletedObjectiveIds.Clear();
        ClaimedObjectiveIds.Clear();
        IsObjectiveTrackCompleted = false;
        
        if (PlanetManager.Instance != null)
        {
            PlanetManager.Instance.currentPlanetIndex = 0;
            PlanetManager.Instance.isPreparingForLaunch = false;
            PlanetManager.Instance.isTraveling = false;
            PlanetManager.Instance.launchPreparationProgress = 0;
            PlanetManager.Instance.lockedLaunchRequirement = 0;
            PlanetManager.Instance.currentLockedDuration = 0; 
        }

        ResearchManager rmReset = ResearchManager.Instance != null ? ResearchManager.Instance : (targetResearchManager != null ? targetResearchManager : FindFirstObjectByType<ResearchManager>());
        if (rmReset != null) {
            targetResearchManager = rmReset;
            if (rmReset.allResearches != null)
            {
                foreach (var item in rmReset.allResearches) 
                    if (item != null) item.currentLevel = 0;
            }
            rmReset.RecalculateAllResearches();
        }

        SpaceshipManager smReset = SpaceshipManager.Instance != null ? SpaceshipManager.Instance : (spaceshipManager != null ? spaceshipManager : FindFirstObjectByType<SpaceshipManager>());
        if (smReset != null) {
            spaceshipManager = smReset;
            if (smReset.fleet != null)
            {
                foreach (var item in smReset.fleet) 
                    if (item != null) item.currentLevel = 0;
            }
        }

        if (planetVisuals != null) planetVisuals.ResetVisuals();

        _cachedSavedStationSnapshot = null;
        if (OrbitalStationManager.ActiveInstance != null)
        {
            OrbitalStationManager.ActiveInstance.ResetAllForHardReset();
        }
        if (StationBonuses.Instance != null)
        {
            StationBonuses.Instance.SetModuleLevels(1, 1, 1, 0, 0);
        }
        if (DroneManager.Instance != null)
        {
            DroneManager.Instance.ResetAllForHardReset();
        }
        StationCoolingBonus = 0f;
        InitializeGameState();
        
        if (PlanetManager.Instance != null && PlanetManager.Instance.planets.Count > 0)
             SceneManager.LoadScene(PlanetManager.Instance.planets[0].sceneName);
        else
             SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void ResetAllTutorialObjectiveProgress()
    {
        CurrentObjectiveIndex = 0;
        CompletedObjectiveIds.Clear();
        ClaimedObjectiveIds.Clear();
        IsObjectiveTrackCompleted = false;
    }

    private void LoadObjectiveProgressFromSaveData(SaveData data)
    {
        if (data == null) return;
        CurrentObjectiveIndex = Mathf.Max(0, data.currentObjectiveIndex);
        CompletedObjectiveIds = data.completedObjectiveIds != null
            ? new List<string>(data.completedObjectiveIds)
            : new List<string>();
        ClaimedObjectiveIds = data.claimedObjectiveIds != null
            ? new List<string>(data.claimedObjectiveIds)
            : new List<string>();
        IsObjectiveTrackCompleted = data.isObjectiveTrackCompleted;

        // Migrazione sicura per salvataggi esistenti già avanzati oltre il Pianeta 1
        if (!IsObjectiveTrackCompleted && data.isTutorialCompleted && data.currentPlanetIndex > 0 && ClaimedObjectiveIds.Count == 0)
        {
            IsObjectiveTrackCompleted = true;
        }
    }

    public void OverrideEmitterCount(int value)
    {
        EmitterCount = value;
        RecalculateCaps();
    }

    /// <summary>
    /// Restituisce il numero iniziale di emitter all'arrivo su un pianeta:
    /// 0 sul primo pianeta (richiede il click sul tasto Energy), 1 sui pianeti successivi.
    /// </summary>
    public static int GetInitialEmitterCountForPlanet(int planetIndex)
    {
        return planetIndex > 0 ? 1 : 0;
    }

    public float GetEmitterGrowthProgress()
    {
        if (EmitterCount >= EmitterCap) return 0f;
        return (float)_emitterAccumulator; 
    }

    #region Statistiche di Gioco
    /// <summary>
    /// Incrementa il conteggio degli asteroidi abbattuti.
    /// </summary>
    public void RecordAsteroidDestroyed()
    {
        AsteroidsDestroyed++;
        OnStatisticsUpdated?.Invoke();
    }

    /// <summary>
    /// Incrementa il conteggio delle sonde inviate (manuali o automatiche dagli avamposti).
    /// </summary>
    public void RecordProbeSent(int count = 1)
    {
        if (count <= 0) return;
        ProbesSent += count;
        OnStatisticsUpdated?.Invoke();
    }

    /// <summary>
    /// Ritorna l'energia prodotta nel pianeta attuale formattata secondo gli standard dell'UI (es. 1.25M, 3.40B).
    /// </summary>
    public string GetFormattedCurrentPlanetEnergy(int decimals = 2)
    {
        return NumberFormatter.Format(CurrentPlanetEnergyProduced, decimals);
    }

    /// <summary>
    /// Ritorna l'energia complessiva totale prodotta dall'inizio del gioco formattata.
    /// </summary>
    public string GetFormattedTotalEnergy(int decimals = 2)
    {
        return NumberFormatter.Format(TotalLifetimeEarnings, decimals);
    }

    /// <summary>
    /// Ritorna il numero di asteroidi abbattuti formattato con separatore delle migliaia.
    /// </summary>
    public string GetFormattedAsteroidsDestroyed()
    {
        return AsteroidsDestroyed.ToString("N0");
    }

    /// <summary>
    /// Ritorna il numero di sonde inviate formattato con separatore delle migliaia.
    /// </summary>
    public string GetFormattedProbesSent()
    {
        return ProbesSent.ToString("N0");
    }

    /// <summary>
    /// Quantità stimata di guadagno di Iridio Puro all'ora garantita dalla rete di avamposti colonizzati.
    /// </summary>
    public int IridiumPerHour => DroneManager.Instance != null ? DroneManager.Instance.GetTotalPassiveIridiumPerHour() : 0;

    /// <summary>
    /// Ritorna la quantità di Iridio Puro guadagnata all'ora formattata con separatore delle migliaia.
    /// </summary>
    public string GetFormattedIridiumPerHour()
    {
        return IridiumPerHour.ToString("N0");
    }

    /// <summary>
    /// Notifica tutti i componenti sottoscritti che una statistica di gioco è stata aggiornata.
    /// </summary>
    public void NotifyStatisticsUpdated()
    {
        OnStatisticsUpdated?.Invoke();
    }

    /// <summary>
    /// Numero di destinazioni delle sonde interamente esplorate e cartografate (scansione 100%).
    /// </summary>
    public int ExploredDestinationsCount => DroneManager.Instance != null ? DroneManager.Instance.GetExploredSectorsCount() : 0;

    /// <summary>
    /// Numero di destinazioni delle sonde colonizzate con successo (avamposti operativi).
    /// </summary>
    public int ColonizedDestinationsCount => DroneManager.Instance != null ? DroneManager.Instance.GetColonizedSectorsCount() : 0;

    /// <summary>
    /// Numero totale di destinazioni delle sonde registrate nel gioco.
    /// </summary>
    public int TotalDestinationsCount => DroneManager.Instance != null ? DroneManager.Instance.GetTotalSectorsCount() : 0;

    /// <summary>
    /// Ritorna il numero di destinazioni esplorate formattato (es. "3" o "3 / 12").
    /// </summary>
    public string GetFormattedExploredDestinations(bool showTotalRatio = false)
    {
        if (showTotalRatio)
        {
            return $"{ExploredDestinationsCount} / {TotalDestinationsCount}";
        }
        return ExploredDestinationsCount.ToString("N0");
    }

    /// <summary>
    /// Ritorna il numero di destinazioni colonizzate formattato (es. "1" o "1 / 12").
    /// </summary>
    public string GetFormattedColonizedDestinations(bool showTotalRatio = false)
    {
        if (showTotalRatio)
        {
            return $"{ColonizedDestinationsCount} / {TotalDestinationsCount}";
        }
        return ColonizedDestinationsCount.ToString("N0");
    }
    #endregion

    #region UI Proxy Methods
    public void OpenStatisticsPanel() => StatisticsUI.OpenStats();
    public void CloseStatisticsPanel() => StatisticsUI.CloseStats();
    public void ToggleStatisticsPanel() => StatisticsUI.ToggleStats();
    #endregion

    private void CacheStationSnapshot(SaveData src)
    {
        if (src == null) return;
        var snap = new SaveData
        {
            orbitalStationVisualStage = src.orbitalStationVisualStage,
            stationLogisticsBayLevel = src.stationLogisticsBayLevel,
            stationCommunicationLevel = src.stationCommunicationLevel,
            stationOrbitalLabLevel = src.stationOrbitalLabLevel,
            stationVaultLevel = src.stationVaultLevel,
            stationSolarLevel = src.stationSolarLevel,
            stationCondenserLevel = src.stationCondenserLevel,
            stationAstrolabeLevel = src.stationAstrolabeLevel,
            purchasedStationPieces = src.purchasedStationPieces != null
                ? new List<string>(src.purchasedStationPieces)
                : new List<string>(),
            activeStationConstructions = new List<StationConstructionSaveData>()
        };

        if (src.activeStationConstructions != null)
        {
            for (int i = 0; i < src.activeStationConstructions.Count; i++)
            {
                var c = src.activeStationConstructions[i];
                if (c == null) continue;
                snap.activeStationConstructions.Add(new StationConstructionSaveData
                {
                    pieceId = c.pieceId,
                    targetLevel = c.targetLevel,
                    startTimestampUTC = c.startTimestampUTC,
                    durationSeconds = c.durationSeconds
                });
            }
        }

        _cachedSavedStationSnapshot = snap;
    }

    private void ApplyCachedStationSnapshot(SaveData dst)
    {
        if (dst == null || _cachedSavedStationSnapshot == null) return;
        dst.orbitalStationVisualStage = _cachedSavedStationSnapshot.orbitalStationVisualStage;
        dst.stationLogisticsBayLevel = _cachedSavedStationSnapshot.stationLogisticsBayLevel;
        dst.stationCommunicationLevel = _cachedSavedStationSnapshot.stationCommunicationLevel;
        dst.stationOrbitalLabLevel = _cachedSavedStationSnapshot.stationOrbitalLabLevel;
        dst.stationVaultLevel = _cachedSavedStationSnapshot.stationVaultLevel;
        dst.stationSolarLevel = _cachedSavedStationSnapshot.stationSolarLevel;
        dst.stationCondenserLevel = _cachedSavedStationSnapshot.stationCondenserLevel;
        dst.stationAstrolabeLevel = _cachedSavedStationSnapshot.stationAstrolabeLevel;

        if (dst.purchasedStationPieces == null) dst.purchasedStationPieces = new List<string>();
        else dst.purchasedStationPieces.Clear();
        if (_cachedSavedStationSnapshot.purchasedStationPieces != null)
        {
            dst.purchasedStationPieces.AddRange(_cachedSavedStationSnapshot.purchasedStationPieces);
        }

        if (dst.activeStationConstructions == null) dst.activeStationConstructions = new List<StationConstructionSaveData>();
        else dst.activeStationConstructions.Clear();
        if (_cachedSavedStationSnapshot.activeStationConstructions != null)
        {
            for (int i = 0; i < _cachedSavedStationSnapshot.activeStationConstructions.Count; i++)
            {
                var c = _cachedSavedStationSnapshot.activeStationConstructions[i];
                if (c == null) continue;
                dst.activeStationConstructions.Add(new StationConstructionSaveData
                {
                    pieceId = c.pieceId,
                    targetLevel = c.targetLevel,
                    startTimestampUTC = c.startTimestampUTC,
                    durationSeconds = c.durationSeconds
                });
            }
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying && Instance == this)
        {
            OnEconomyUpdated?.Invoke();
        }
    }
#endif
}