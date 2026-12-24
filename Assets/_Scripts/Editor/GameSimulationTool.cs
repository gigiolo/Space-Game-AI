using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BreakInfinity;
using UnityEditor;
using UnityEngine;

public class GameSimulationTool : EditorWindow
{
    public enum CampaignPlayerProfile
    {
        AveragePlayer,
        PureZeroBonus,
        OptimisticStation
    }

    public struct PlanetSimulationResult
    {
        public int planetIndex;
        public string planetName;
        public double durationMinutes;
        public int maxTierReached;
        public int highestUnlockedTier;
        public double peakSaturationPercent;
        public double finalSaturationPercent;
        public float peakTemperature;
        public int finalEmitters;
        public int finalEmitterCap;
        public BigDouble finalIncomePerSec;
        public BigDouble finalPlanetValue;
        public BigDouble requiredPlanetValue;
        public double baseLog10;
        public double researchLog10;
        public double stationLog10;
        public double theoriesLog10;
        public double totalPillarLog10;
        public double researchSharePercent;
        public double stationSharePercent;
        public double theoriesSharePercent;
        public int ringStagesBuilt;
        public int dockLevel;
        public int vaultLevel;
        public int astrolabeLevel;
        public int condenserLevel;
        public int sectorsExplored;
        public int sectorsColonized;
        public bool wormholeOpen;
        public double iridiumBalance;
        public double iridiumEarnedFromScans;
        public double iridiumEarnedFromColonies;
        public double iridiumEarnedFromAsteroids;
        public double iridiumSpentRing;
        public double iridiumSpentModules;
        public double iridiumSpentTheories;
        public double iridiumSpentColonization;
        public double energySpentProbes;
        public int probesCompleted;
        public string equippedTheoriesSummary;
        public bool completed;
    }

    public struct CampaignSimulationResult
    {
        public CampaignPlayerProfile profile;
        public float mainLoopTimeExpectedHours;
        public double totalMinutes;
        public double totalHours;
        public bool allPlanetsCompleted;
        public bool isCurveStrictlyMonotonic;
        public List<string> monotonicityFailures;
        public List<PlanetSimulationResult> planets;
        public double p6ResearchLog10;
        public double p6StationLog10;
        public double p6TheoriesLog10;
        public double p6TotalPillarLog10;
        public double p6ResearchSharePercent;
        public double p6StationSharePercent;
        public double p6TheoriesSharePercent;
        public int totalProbesLaunched;
        public int totalProbesCompleted;
        public double totalIridiumFromScans;
        public double totalIridiumFromColonies;
        public double totalIridiumFromAsteroids;
        public double totalIridiumSpentRing;
        public double totalIridiumSpentModules;
        public double totalIridiumSpentTheories;
        public double totalIridiumSpentColonization;
        public double totalEnergySpentProbes;
        public double finalIridiumBalance;
        public int finalRingStages;
        public int finalDockLevel;
        public int finalVaultLevel;
        public int finalAstrolabeLevel;
        public int finalCondenserLevel;
        public int finalSectorsExplored;
        public int finalSectorsColonized;
        public bool finalWormholeOpen;
        public string reportText;
    }

    private struct ProfileFactors
    {
        public double theoryIncome;
        public double theoryLogistics;
        public double theoryEmitterCap;
        public double theoryEmitterGrowth;
        public double theoryResearchDiscount;
        public double theoryTravelDiscount;
        public double theoryTapEfficiency;
        public double theoryCooling;
        public double theoryDroneDiscount;
        public double theoryProbeDuration;
        public double theoryProbeReward;
        public double theoryAsteroidFrequency;
        public double theoryAsteroidReward;
        public double buttonDutyCycle;
    }

    private enum SimMissionType
    {
        Exploration,
        Colonization,
        Research
    }

    private sealed class SimSectorDef
    {
        public string id;
        public int tier;
        public SectorCelestialType celestialType;
        public BigDouble scanEnergyCost;
        public BigDouble colonizationEnergyCost;
        public int durationSeconds;
        public int requiredScans;
        public int requiredColonizationProbes;
        public int minIridiumPerScan;
        public int maxIridiumPerScan;
        public int colonizationIridiumCost;
        public float colonyShipmentIntervalSeconds;
        public int colonyShipmentIridiumAmount;
        public int minDataDrops;
        public int maxDataDrops;
        public List<(string theoryId, int weight)> theoryPool = new List<(string, int)>();
        public int totalPoolWeight;
    }

    private sealed class SimTheoryDef
    {
        public string id;
        public TheoryBonusType bonusType;
        public TheoryRarity rarity;
        public int baseDataRequired;
        public int baseIridiumCost;
        public double baseBonusValue;
        public double bonusPerLevel;

        public double GetBonusAtLevel(int level)
        {
            if (level <= 0) return 0.0;
            return baseBonusValue + bonusPerLevel * (level - 1);
        }
    }

    private sealed class SimSectorState
    {
        public int currentScans;
        public bool isCompleted;
        public int currentColonizationProbes;
        public bool isColonized;
        public bool isWormholeOpen;
        public double colonyShipmentTimer;
    }

    private sealed class SimTheoryState
    {
        public int level;
        public double accumulatedData;
    }

    private sealed class SimActiveDrone
    {
        public SimSectorDef sector;
        public SimMissionType missionType;
        public double remainingSeconds;
    }

    private float simulationStepSeconds = 60f;
    private bool autoBuyUpgrades = true;

    // --- CAMPAIGN SIMULATOR UI STATE ---
    private CampaignPlayerProfile _campaignProfile = CampaignPlayerProfile.AveragePlayer;
    private float _editModeExpectedHours = GameManager.BASELINE_MAIN_LOOP_HOURS;
    private string _campaignReportPreview = "Premi 'Simula Campagna Completa (P1 -> P6)' per verificare la curva in EditMode o PlayMode.";

    // --- DATI REPORT PLAYMODE ---
    private double _totalSimulatedSeconds = 0;
    private List<string> _reportLog = new List<string>();
    private Vector2 _scrollPos;
    private bool _showThermalSettings = false;

    [MenuItem("Tools/Space Inc/Game Simulator")]
    public static void ShowWindow()
    {
        GetWindow<GameSimulationTool>("Game Simulator");
    }

    private void OnGUI()
    {
        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

        // =========================================================================
        // SEZIONE 1: SIMULATORE CAMPAGNA COMPLETA (P1 -> P6) - DISPONIBILE IN EDITMODE
        // =========================================================================
        GUILayout.Label("SIMULATORE CAMPAGNA COMPLETA (P1 -> P6)", EditorStyles.boldLabel);
        _campaignProfile = (CampaignPlayerProfile)EditorGUILayout.EnumPopup("Profilo Giocatore:", _campaignProfile);

        if (Application.isPlaying && GameManager.Instance != null)
        {
            GameManager.Instance.mainLoopTimeExpectedHours = EditorGUILayout.Slider(
                "Main Loop Expected Hours",
                GameManager.Instance.mainLoopTimeExpectedHours,
                0.25f,
                48.0f);
            _editModeExpectedHours = GameManager.Instance.mainLoopTimeExpectedHours;
        }
        else
        {
            _editModeExpectedHours = EditorGUILayout.Slider(
                "Main Loop Expected Hours",
                _editModeExpectedHours,
                0.25f,
                48.0f);
        }

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Simula Campagna Completa (P1 -> P6)", GUILayout.Height(34)))
        {
            var res = RunCampaignSimulation(_campaignProfile, _editModeExpectedHours);
            _campaignReportPreview = res.reportText;
            Debug.Log(res.reportText);
        }
        if (GUILayout.Button("Confronta 3h / 6h / 12h + 0-Bonus", GUILayout.Height(34)))
        {
            _campaignReportPreview = BuildComparisonReport();
            Debug.Log(_campaignReportPreview);
        }
        GUILayout.EndHorizontal();

        EditorGUILayout.HelpBox(_campaignReportPreview, MessageType.None);
        GUILayout.Space(12);

        // =========================================================================
        // SEZIONE 2: TELEMETRIA E CONTROLLI LIVE PLAYMODE
        // =========================================================================
        if (!Application.isPlaying || GameManager.Instance == null)
        {
            EditorGUILayout.HelpBox("Premi PLAY per attivare anche la telemetria live, i controlli termodinamici e gli skip temporali runtime.", MessageType.Info);
            EditorGUILayout.EndScrollView();
            return;
        }

        GUILayout.Label("STATISTICHE ATTUALI (LIVE)", EditorStyles.boldLabel);
        try
        {
            EditorGUILayout.LabelField("Tempo Simulato:", FormatTime(_totalSimulatedSeconds));
            EditorGUILayout.LabelField("Main Loop Scale:", $"{GameManager.Instance.MainLoopTempoScale:F2}x (Target {GameManager.Instance.mainLoopTimeExpectedHours:F1}h)");
            EditorGUILayout.LabelField("Energy:", FormatNumber(GameManager.Instance.CurrentEnergy));
            EditorGUILayout.LabelField("Income (Reale):", FormatNumber(GameManager.Instance.EffectiveIncomePerSec));
            EditorGUILayout.LabelField("Prod. Lorda (No Cap):", FormatNumber(GameManager.Instance.RawProductionRate));
            EditorGUILayout.LabelField("Logistics Cap:", FormatNumber(GameManager.Instance.LogisticsCap));
            EditorGUILayout.LabelField("Emitters:", $"{GameManager.Instance.EmitterCount} / {GameManager.Instance.EmitterCap}");

            GUILayout.Space(5);
            EditorGUILayout.LabelField("Temperatura:", $"{GameManager.Instance.CurrentTemperature:F2} (Efficienza: {GameManager.Instance.ThermalEfficiency * 100f:F1}%)");
            EditorGUILayout.LabelField("Condensatori Pulsante:", $"{GameManager.Instance.EnergyButtonFillAmount * 100f:F0}% ({GameManager.Instance.CurrentEnergyButtonState})");
            if (GameManager.Instance.ButtonThermalInertia > 0f)
            {
                EditorGUILayout.LabelField("Inerzia Termica Residua:", $"+{GameManager.Instance.ButtonThermalInertia:F4}/s");
            }
            if (GameManager.Instance.IsMeltdownActive)
            {
                EditorGUILayout.HelpBox($"ALLARME TERMICO: Resa bloccata al minimo ({GameManager.Instance.minThermalEfficiency * 100f:F0}%)", MessageType.Warning);
            }

            GUILayout.Space(5);
            EditorGUILayout.LabelField("Nodi Scientifici (Attuali):", FormatNumber(GameManager.Instance.ScientificNodes));
            EditorGUILayout.LabelField("Nodi Potenziali (Reset):", FormatNumber(GameManager.Instance.CalculatePotentialNodes()));

            if (PlanetManager.Instance != null)
            {
                int pIndex = PlanetManager.Instance.currentPlanetIndex + 1;
                BigDouble pValue = PlanetManager.Instance.CalculatePlanetValue();
                var pData = PlanetManager.Instance.GetCurrentPlanetData();
                string reqString = pData != null ? FormatNumber(pData.GetRequiredPlanetValue()) : "MAX";

                EditorGUILayout.LabelField("Pianeta Attuale:", $"Pianeta {pIndex}");
                EditorGUILayout.LabelField("Valore Pianeta:", $"{FormatNumber(pValue)} / {reqString}");
            }
        }
        catch { }

        GUILayout.Space(8);
        _showThermalSettings = EditorGUILayout.Foldout(_showThermalSettings, "TARATURA LIVE TERMODINAMICA & PULSANTE", true, EditorStyles.foldoutHeader);
        if (_showThermalSettings)
        {
            EditorGUI.indentLevel++;

            EditorGUILayout.LabelField("Pacing Generale:", EditorStyles.boldLabel);
            GameManager.Instance.mainLoopTimeExpectedHours = EditorGUILayout.Slider("Durata Attesa Campagna (ore)", GameManager.Instance.mainLoopTimeExpectedHours, 0.25f, 48f);

            GUILayout.Space(4);
            EditorGUILayout.LabelField("Energy Button (SafeZone & Overdrive):", EditorStyles.boldLabel);
            GameManager.Instance.energyButton_RampUpDuration = EditorGUILayout.Slider("Tempo Salita SafeZone (s)", GameManager.Instance.energyButton_RampUpDuration, 2f, 20f);
            GameManager.Instance.energyButton_MaxMultiplier = EditorGUILayout.Slider("Moltiplicatore Base SafeZone", GameManager.Instance.energyButton_MaxMultiplier, 1.5f, 10f);
            GameManager.Instance.energyButton_OverdriveBonus = EditorGUILayout.Slider("Bonus Overdrive (% extra)", GameManager.Instance.energyButton_OverdriveBonus, 0.05f, 0.50f);
            GameManager.Instance.energyButton_OverdriveRampDuration = EditorGUILayout.Slider("Tempo Salita Overdrive (s)", GameManager.Instance.energyButton_OverdriveRampDuration, 0.5f, 5.0f);
            GameManager.Instance.energyButton_HeatSpikeDuration = EditorGUILayout.Slider("Durata Spike Calore (s)", GameManager.Instance.energyButton_HeatSpikeDuration, 1f, 10f);
            GameManager.Instance.energyButton_MaxTotalHoldDuration = EditorGUILayout.Slider("Cutoff Sicurezza Tenuta (s)", GameManager.Instance.energyButton_MaxTotalHoldDuration, 5f, 30f);
            GameManager.Instance.energyButton_MaxHeatBurst = EditorGUILayout.Slider("Calore Max Overheat", GameManager.Instance.energyButton_MaxHeatBurst, 0.10f, 1.0f);
            GameManager.Instance.energyButton_ThermalInertiaDuration = EditorGUILayout.Slider("Inerzia Termica (s)", GameManager.Instance.energyButton_ThermalInertiaDuration, 0.5f, 5.0f);
            GameManager.Instance.energyButton_InertiaTransferRatio = EditorGUILayout.Slider("Rapporto Inerzia", GameManager.Instance.energyButton_InertiaTransferRatio, 0.05f, 0.80f);
            GameManager.Instance.energyButton_CondenserRechargeDuration = EditorGUILayout.Slider("Tempo Ricarica Dischetto (s)", GameManager.Instance.energyButton_CondenserRechargeDuration, 2f, 20f);

            GUILayout.Space(4);
            EditorGUILayout.LabelField("Rete & Dissipazione (0.0 .. 1.0):", EditorStyles.boldLabel);
            GameManager.Instance.minThermalEfficiency = EditorGUILayout.Slider("Efficienza Minima a T=1.0", GameManager.Instance.minThermalEfficiency, 0.01f, 0.20f);
            GameManager.Instance.bottleneckHeatCoefficient = EditorGUILayout.Slider("Coeff. Calore Logistica", GameManager.Instance.bottleneckHeatCoefficient, 0.0005f, 0.02f);
            GameManager.Instance.baseNaturalDissipation = EditorGUILayout.Slider("Dissipazione Naturale", GameManager.Instance.baseNaturalDissipation, 0.0005f, 0.02f);

            EditorGUI.indentLevel--;
        }

        GUILayout.Space(10);
        autoBuyUpgrades = EditorGUILayout.Toggle("Auto-Buy Upgrades", autoBuyUpgrades);

        GUILayout.Space(10);
        GUILayout.Label("SIMULAZIONE STEP LIVE", EditorStyles.boldLabel);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+ 1 Min", GUILayout.Height(30))) SimulateTime(60);
        if (GUILayout.Button("+ 10 Min", GUILayout.Height(30))) SimulateTime(600);
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+ 1 Ora", GUILayout.Height(30))) SimulateTime(3600);
        if (GUILayout.Button("+ 6 Ore", GUILayout.Height(30))) SimulateTime(21600);
        if (GUILayout.Button("+ 24 Ore", GUILayout.Height(30))) SimulateTime(86400);
        GUILayout.EndHorizontal();

        GUILayout.Space(15);

        GUILayout.Label($"REPORT ({_reportLog.Count} righe)", EditorStyles.boldLabel);
        if (GUILayout.Button("COPIA CSV (Per Excel)", GUILayout.Height(34)))
        {
            CopyToClipboard();
        }

        GUILayout.Space(5);
        GUILayout.Label("Anteprima Log (Ultime righe):", EditorStyles.miniLabel);

        string preview = "";
        int start = Mathf.Max(0, _reportLog.Count - 5);
        for (int i = start; i < _reportLog.Count; i++) preview += _reportLog[i] + "\n";

        EditorGUILayout.HelpBox(preview, MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    // =========================================================================
    // MOTORE DETERMINISTICO DI SIMULAZIONE CAMPAGNA P1 -> P6 (EDITMODE + TESTS)
    // =========================================================================
    public static CampaignSimulationResult RunCampaignSimulation(
        CampaignPlayerProfile profile,
        float mainLoopTimeExpectedHours = GameManager.BASELINE_MAIN_LOOP_HOURS,
        IList<ResearchDefinition> customResearches = null,
        IList<TierRequirement> customTierRequirements = null,
        IList<PlanetData> customPlanets = null,
        double initialLogisticsCap = 0.07,
        IList<SectorTargetSO> customSectors = null,
        IList<PhysicalTheorySO> customTheories = null)
    {
        float clampedHours = Mathf.Max(0.25f, mainLoopTimeExpectedHours);
        double tempoScale = GameManager.BASELINE_MAIN_LOOP_HOURS / clampedHours;

        List<ResearchDefinition> researches = (customResearches != null && customResearches.Count > 0)
            ? customResearches.Where(r => r != null).OrderBy(r => r.tier).ThenBy(r => !string.IsNullOrEmpty(r.id) ? r.id : r.name, StringComparer.Ordinal).ToList()
            : Resources.LoadAll<ResearchDefinition>("ResearchData")
                .Where(r => r != null)
                .OrderBy(r => r.tier)
                .ThenBy(r => !string.IsNullOrEmpty(r.id) ? r.id : r.name, StringComparer.Ordinal)
                .ToList();

        List<TierRequirement> tierRequirements = (customTierRequirements != null && customTierRequirements.Count > 0)
            ? new List<TierRequirement>(customTierRequirements)
            : ResearchManager.GetDefaultTierRequirements();

        Dictionary<int, int> reqMap = new Dictionary<int, int>();
        foreach (var req in tierRequirements)
        {
            if (req != null) reqMap[req.tierLevel] = req.requiredTotalUpgrades;
        }

        List<PlanetData> planets = (customPlanets != null && customPlanets.Count > 0)
            ? customPlanets.Where(p => p != null).ToList()
            : LoadSortedPlanets();

        List<SimSectorDef> simSectors = LoadSimSectors(customSectors);
        Dictionary<string, SimTheoryDef> simTheories = LoadSimTheories(customTheories);
        List<string> sortedTheoryIds = simTheories.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();

        bool isZeroBonus = profile == CampaignPlayerProfile.PureZeroBonus;
        bool isOptimistic = profile == CampaignPlayerProfile.OptimisticStation;
        double asteroidCatchRate = isZeroBonus ? 0.0 : (isOptimistic ? 0.50 : 0.25);
        double buttonDutyCycle = isZeroBonus ? 0.0 : (isOptimistic ? 0.08 : 0.06);
        double probeTurnaroundSeconds = isZeroBonus ? 0.0 : (isOptimistic ? 0.0 : 30.0);

        // Stato persistente attraverso i pianeti (moduli Stazione, Iridio, Settori, Sonde, Teorie)
        double iridium = 0.0;
        int ringLevel = 0;
        int dockLevel = 0;
        int vaultLevel = 0;
        int condenserLevel = 0;
        int astrolabeLevel = 0;

        double totalIriScans = 0.0;
        double totalIriColonies = 0.0;
        double totalIriAsteroids = 0.0;
        double totalIriSpentRing = 0.0;
        double totalIriSpentModules = 0.0;
        double totalIriSpentTheories = 0.0;
        double totalIriSpentColonization = 0.0;
        double totalEnergySpentProbes = 0.0;
        int totalProbesLaunched = 0;
        int totalProbesCompleted = 0;

        var sectorStates = new Dictionary<string, SimSectorState>(simSectors.Count);
        for (int i = 0; i < simSectors.Count; i++)
        {
            sectorStates[simSectors[i].id] = new SimSectorState();
        }

        var theoryStates = new Dictionary<string, SimTheoryState>(simTheories.Count);
        for (int i = 0; i < sortedTheoryIds.Count; i++)
        {
            theoryStates[sortedTheoryIds[i]] = new SimTheoryState();
        }

        var activeDrones = new List<SimActiveDrone>(3);
        var equippedTheoryIds = new List<string>(5);
        double asteroidTimer = 20.0 / tempoScale;

        List<string> monoFailures = CheckTierMonotonicity(researches);
        var planetResults = new List<PlanetSimulationResult>(planets.Count);
        double totalSeconds = 0.0;
        bool allDone = planets.Count > 0;
        string p1Checkpoint60s = null;

        // Passo temporale adattivo: dt * tempoScale = 5.0s costanti su tutto il range [0.25h, 48.0h] per invarianza esatta
        double dt = 5.0 / tempoScale;
        double maxPlanetSimSeconds = (12.0 * 3600.0) / tempoScale;

        for (int pIdx = 0; pIdx < planets.Count; pIdx++)
        {
            PlanetData planet = planets[pIdx];

            int[] levels = new int[researches.Count];
            BigDouble energy = new BigDouble(0);
            int emitters = 1; // Planet 1 starts at 0 in PlayMode tutorial (first click/tap adds 1), Planets 2..6 start at 1
            double emitterAccumulator = 0.0;
            float temp = 0f;
            double pTime = 0.0;
            double peakSat = 0.0;
            float peakTemp = 0f;
            int maxTier = 1;
            int highestUnlockedTier = 1;
            bool completed = false;

            double pIriScans = 0.0;
            double pIriColonies = 0.0;
            double pIriAsteroids = 0.0;
            double pIriSpentRing = 0.0;
            double pIriSpentModules = 0.0;
            double pIriSpentTheories = 0.0;
            double pIriSpentColonization = 0.0;
            double pEnergySpentProbes = 0.0;
            int pProbesCompleted = 0;

            BigDouble planetMult = planet.productionMultiplier > 0 ? planet.productionMultiplier : (BigDouble)1;
            BigDouble balanceFactor = planet.balanceFactor > 0 ? planet.balanceFactor : (BigDouble)1;
            BigDouble finalReqValue = planet.requiredPlanetValue;

            BigDouble finalIncome = 0;
            BigDouble finalPlanetValue = 0;
            int finalEmitterCap = 1;
            double finalSat = 0.0;
            double finalBaseLog10 = 0.0;
            double finalResLog10 = 0.0;
            double finalStaLog10 = 0.0;
            double finalThLog10 = 0.0;

            while (pTime < maxPlanetSimSeconds)
            {
                RefreshEquippedTheories(isZeroBonus, astrolabeLevel, simTheories, theoryStates, sortedTheoryIds, equippedTheoryIds);
                ProfileFactors factors = ComputeTheoryFactors(equippedTheoryIds, simTheories, theoryStates, buttonDutyCycle);

                double vaultMult = 1.0 + vaultLevel * 0.25;
                double ringMult = StationBonuses.CalculateOrbitalRingMultiplierForStages(ringLevel);
                float stationCoolingBonus = condenserLevel * 0.0005f;
                double dockDurationMult = 1.0 - dockLevel * 0.05;
                BigDouble reqValue = planet.requiredPlanetValue / (1.0 + factors.theoryTravelDiscount);
                finalReqValue = reqValue;

                BigDouble resMult = 1;
                BigDouble logMult = 1;
                double logAddBonus = 0.0;
                int capBonus = 0;
                double speedBonus = 0.0;
                float clickBonus = 0f;
                float coolBonus = 0f;

                for (int i = 0; i < researches.Count; i++)
                {
                    int lv = levels[i];
                    if (lv <= 0) continue;
                    ResearchDefinition def = researches[i];
                    if (def.tier > maxTier) maxTier = def.tier;

                    if (def.target == ResearchTarget.GlobalProduction && def.type == ResearchType.Multiplier)
                    {
                        resMult *= def.isExponentialBonus ? BigDouble.Pow(def.bonusValue, lv) : (1.0 + def.bonusValue * lv);
                    }
                    else if (def.target == ResearchTarget.LogisticsCapacity && def.type == ResearchType.Multiplier)
                    {
                        logMult *= def.isExponentialBonus ? BigDouble.Pow(def.bonusValue, lv) : (1.0 + def.bonusValue * lv);
                    }
                    else if (def.target == ResearchTarget.ProductionAndLogistics && def.type == ResearchType.Multiplier)
                    {
                        BigDouble hybMult = def.isExponentialBonus ? BigDouble.Pow(def.bonusValue, lv) : (1.0 + def.bonusValue * lv);
                        resMult *= hybMult;
                        logMult *= hybMult;
                    }
                    else if (def.type == ResearchType.Additive)
                    {
                        double totalAdd = def.bonusValue * lv;
                        if (def.target == ResearchTarget.LogisticsCapacity) logAddBonus += totalAdd;
                        else if (def.target == ResearchTarget.EmitterMaxCap) capBonus += (int)totalAdd;
                        else if (def.target == ResearchTarget.EmitterProductionSpeed) speedBonus += totalAdd;
                        else if (def.target == ResearchTarget.ClickPower) clickBonus += (float)totalAdd;
                        else if (def.target == ResearchTarget.CoolingCapacity) coolBonus += (float)totalAdd;
                    }
                }

                double rawCap = (1.0 + capBonus) * (1.0 + factors.theoryEmitterCap);
                int emitterCap = rawCap >= int.MaxValue ? int.MaxValue : Mathf.Max(1, (int)Math.Round(rawCap));
                finalEmitterCap = emitterCap;

                BigDouble rawPassive = emitters * 0.01 * resMult * planetMult * (1.0 + factors.theoryIncome) * ringMult * tempoScale;
                BigDouble logCap = (initialLogisticsCap + logAddBonus) * logMult * planetMult * (1.0 + factors.theoryLogistics) * ringMult * tempoScale;

                if (pIdx == 0 && p1Checkpoint60s == null && pTime >= 60.0 / tempoScale)
                {
                    int totalUpg60 = 0;
                    for (int i = 0; i < levels.Length; i++) totalUpg60 += levels[i];
                    p1Checkpoint60s = $"P1@60s: Upg={totalUpg60}, Emit={emitters}/{emitterCap}, Sat={(logCap > 0 ? (rawPassive / logCap).ToDouble() * 100.0 : 0.0):F0}%, Energy={NumberFormatter.Format(energy)}";
                }

                double sat = logCap > 0 ? (rawPassive / logCap).ToDouble() : 0.0;
                if (sat > peakSat) peakSat = sat;

                float thermalEff = Mathf.Lerp(1.0f, 0.05f, Mathf.Clamp01(temp));
                float overload = (rawPassive > logCap) ? Mathf.Min(5.0f, Mathf.Max(0f, (float)(sat - 1.0))) : 0f;
                float qIn = overload * 0.0040f * thermalEff;
                float qOut = (0.0020f + coolBonus + stationCoolingBonus) * (float)(1.0 + factors.theoryCooling);
                temp = Mathf.Clamp01(temp + (qIn - qOut) * (float)(dt * tempoScale));
                if (temp > peakTemp) peakTemp = temp;
                thermalEff = Mathf.Lerp(1.0f, 0.05f, temp);

                double avgButtonMult = 1.0 + factors.buttonDutyCycle * (((3.0 + clickBonus) * (1.0 + factors.theoryTapEfficiency)) - 1.0);
                BigDouble effIncome = BigDouble.Min(rawPassive * avgButtonMult, logCap * avgButtonMult) * thermalEff;
                BigDouble nomStable = BigDouble.Min(rawPassive, logCap) / tempoScale;
                BigDouble currentPlanetValue = nomStable * emitterCap * balanceFactor;

                finalIncome = effIncome;
                finalPlanetValue = currentPlanetValue;
                finalSat = sat;

                // Decomposizione moltiplicativa esatta in log10 verso PlanetValue / RequiredPlanetValue
                // lungo il ramo effettivamente attivo di Min(RawPassive, LogisticsCap):
                bool isLogisticsBottleneck = rawPassive >= logCap;
                BigDouble baseStruct;
                BigDouble resStruct;
                double staStruct;
                double thStruct;

                if (isLogisticsBottleneck)
                {
                    double safeInitLog = Math.Max(1e-9, initialLogisticsCap);
                    baseStruct = safeInitLog * planetMult * balanceFactor;
                    resStruct = ((safeInitLog + logAddBonus) / safeInitLog) * logMult * (1.0 + capBonus);
                    staStruct = Math.Max(1.0, ringMult);
                    thStruct = Math.Max(1.0, (1.0 + factors.theoryLogistics) * (1.0 + factors.theoryEmitterCap) * (1.0 + factors.theoryTravelDiscount));
                }
                else
                {
                    double emittersFromRes = Math.Min(Math.Max(1, emitters), 1.0 + capBonus);
                    double emittersFromTh = Math.Max(1.0, Math.Max(1, emitters) / Math.Max(1.0, 1.0 + capBonus));
                    baseStruct = 0.01 * planetMult * balanceFactor;
                    resStruct = resMult * emittersFromRes * (1.0 + capBonus);
                    staStruct = Math.Max(1.0, ringMult);
                    thStruct = Math.Max(1.0, (1.0 + factors.theoryIncome) * emittersFromTh * (1.0 + factors.theoryEmitterCap) * (1.0 + factors.theoryTravelDiscount));
                }

                finalBaseLog10 = baseStruct > 0 ? BigDouble.Log10(baseStruct) : 0.0;
                finalResLog10 = resStruct > 1 ? BigDouble.Log10(resStruct) : 0.0;
                finalStaLog10 = Math.Log10(staStruct);
                finalThLog10 = Math.Log10(thStruct);

                if (currentPlanetValue >= reqValue
                    && IsPlanetSectorRequirementMet(isZeroBonus, pIdx, simSectors, sectorStates)
                    && IsPlanetStationPrerequisiteMet(isZeroBonus, pIdx, ringLevel))
                {
                    completed = true;
                    break;
                }

                energy += effIncome * dt;
                pTime += dt;

                if (emitters < emitterCap)
                {
                    double growthSpeed = (0.5 + speedBonus) * (1.0 + factors.theoryEmitterGrowth) * tempoScale;
                    emitterAccumulator += growthSpeed * dt;
                    if (emitterAccumulator >= 1.0)
                    {
                        int add = Math.Min((int)emitterAccumulator, emitterCap - emitters);
                        emitters += add;
                        emitterAccumulator -= add;
                    }
                }

                if (!isZeroBonus)
                {
                    // A. Asteroidi (attivi solo dopo mod_vault Lv.1)
                    if (vaultLevel >= 1 && asteroidCatchRate > 0.0)
                    {
                        asteroidTimer -= dt * (1.0 + factors.theoryAsteroidFrequency);
                        while (asteroidTimer <= 0.0)
                        {
                            asteroidTimer += 20.0 / tempoScale;
                            double astGain = 6.0 * asteroidCatchRate * (1.0 + factors.theoryAsteroidReward) * vaultMult;
                            iridium += astGain;
                            totalIriAsteroids += astGain;
                            pIriAsteroids += astGain;
                        }
                    }

                    // B. Spedizioni automatiche delle colonie
                    for (int sIdx = 0; sIdx < simSectors.Count; sIdx++)
                    {
                        SimSectorDef sec = simSectors[sIdx];
                        SimSectorState st = sectorStates[sec.id];
                        if (!st.isColonized) continue;
                        st.colonyShipmentTimer += dt * tempoScale;
                        while (st.colonyShipmentTimer >= sec.colonyShipmentIntervalSeconds)
                        {
                            st.colonyShipmentTimer -= sec.colonyShipmentIntervalSeconds;
                            double colGain = Math.Max(1, (int)Math.Round(sec.colonyShipmentIridiumAmount * vaultMult));
                            iridium += colGain;
                            totalIriColonies += colGain;
                            pIriColonies += colGain;
                        }
                    }

                    // C. Rientro sonde attive -> Iridio, Dati Teorie, Scansioni, Colonie & Wormhole
                    for (int dIdx = activeDrones.Count - 1; dIdx >= 0; dIdx--)
                    {
                        SimActiveDrone drone = activeDrones[dIdx];
                        drone.remainingSeconds -= dt;
                        if (drone.remainingSeconds > 0.0) continue;

                        activeDrones.RemoveAt(dIdx);
                        totalProbesCompleted++;
                        pProbesCompleted++;

                        SimSectorDef sec = drone.sector;
                        SimSectorState st = sectorStates[sec.id];
                        if (drone.missionType == SimMissionType.Colonization)
                        {
                            st.currentColonizationProbes++;
                            if (sec.celestialType == SectorCelestialType.RemoteStar && st.currentColonizationProbes >= sec.requiredColonizationProbes)
                            {
                                st.isWormholeOpen = true;
                            }
                            if (st.currentColonizationProbes >= sec.requiredColonizationProbes && !st.isColonized)
                            {
                                st.isColonized = true;
                                st.colonyShipmentTimer = 0.0;
                            }
                        }
                        else
                        {
                            if (drone.missionType == SimMissionType.Exploration)
                            {
                                st.currentScans++;
                                if (st.currentScans >= sec.requiredScans)
                                {
                                    st.isCompleted = true;
                                }
                                double scanGain = 0.5 * (sec.minIridiumPerScan + sec.maxIridiumPerScan) * vaultMult * (1.0 + factors.theoryProbeReward);
                                iridium += scanGain;
                                totalIriScans += scanGain;
                                pIriScans += scanGain;
                            }

                            double expectedDrops = 0.5 * (sec.minDataDrops + sec.maxDataDrops) * (1.0 + factors.theoryProbeReward);
                            if (sec.totalPoolWeight > 0 && expectedDrops > 0.0)
                            {
                                for (int tpIdx = 0; tpIdx < sec.theoryPool.Count; tpIdx++)
                                {
                                    var tp = sec.theoryPool[tpIdx];
                                    if (theoryStates.TryGetValue(tp.theoryId, out SimTheoryState tState))
                                    {
                                        tState.accumulatedData += expectedDrops * ((double)tp.weight / sec.totalPoolWeight);
                                    }
                                }
                            }
                        }
                    }

                    // D. Sviluppo/upgrade reale Teorie Fisiche (consumo Dati + Iridio Puro)
                    UpgradeProgressionTheories(
                        simTheories,
                        theoryStates,
                        sortedTheoryIds,
                        ref iridium,
                        ref totalIriSpentTheories,
                        ref pIriSpentTheories);

                    // E. Sblocco moduli Stazione Liv.1 (Energia; Condensatore Liv.1 gratuito da tutorial)
                    if (condenserLevel == 0) condenserLevel = 1;
                    if (vaultLevel == 0 && energy >= 250) { energy -= 250; vaultLevel = 1; }
                    if (dockLevel == 0 && energy >= 500) { energy -= 500; dockLevel = 1; }
                    if (astrolabeLevel == 0 && energy >= 750) { energy -= 750; astrolabeLevel = 1; }
                    if (ringLevel == 0 && energy >= 2500) { energy -= 2500; ringLevel = 1; }

                    // F. Acquisto moduli Stazione (Lv.2..5) e stadi Anello Orbitale (2..40) in Iridio Puro
                    PurchaseStationUpgrades(
                        ref iridium,
                        ref ringLevel,
                        ref dockLevel,
                        ref vaultLevel,
                        ref astrolabeLevel,
                        ref condenserLevel,
                        ref totalIriSpentRing,
                        ref pIriSpentRing,
                        ref totalIriSpentModules,
                        ref pIriSpentModules);

                    // G. Lancio sonde reali sugli slot liberi del Dock
                    bool wormholeOpen = IsAnyWormholeOpen(sectorStates);
                    while (activeDrones.Count < dockLevel)
                    {
                        if (!TrySelectNextProbeMission(
                                simSectors,
                                sectorStates,
                                simTheories,
                                theoryStates,
                                equippedTheoryIds,
                                energy,
                                iridium,
                                factors.theoryDroneDiscount,
                                out SimSectorDef chosenSector,
                                out SimMissionType chosenType,
                                out BigDouble chosenEnergyCost,
                                out double chosenIridiumCost))
                        {
                            break;
                        }

                        energy -= chosenEnergyCost;
                        double energyCostDouble = chosenEnergyCost.ToDouble();
                        if (!double.IsNaN(energyCostDouble) && !double.IsInfinity(energyCostDouble))
                        {
                            totalEnergySpentProbes += energyCostDouble;
                            pEnergySpentProbes += energyCostDouble;
                        }

                        iridium -= chosenIridiumCost;
                        totalIriSpentColonization += chosenIridiumCost;
                        pIriSpentColonization += chosenIridiumCost;

                        double wormholeMult = (chosenSector.tier >= 4 && wormholeOpen) ? 0.25 : 1.0;
                        double baseFlight = chosenSector.durationSeconds * dockDurationMult * wormholeMult / (1.0 + factors.theoryProbeDuration);
                        double effectiveFlight = Math.Max(1.0 / tempoScale, (baseFlight + probeTurnaroundSeconds) / tempoScale);
                        activeDrones.Add(new SimActiveDrone
                        {
                            sector = chosenSector,
                            missionType = chosenType,
                            remainingSeconds = effectiveFlight
                        });
                        totalProbesLaunched++;
                    }
                }

                // H. Acquisto ricerche planetarie (con sconto reale della teoria equipaggiata)
                bool boughtAny = true;
                while (boughtAny)
                {
                    boughtAny = false;
                    int totalUpgrades = 0;
                    for (int i = 0; i < levels.Length; i++) totalUpgrades += levels[i];

                    int curUnlockedTier = 1;
                    for (int t = 2; t <= 14; t++)
                    {
                        if (!reqMap.TryGetValue(t, out int reqCount) || totalUpgrades >= reqCount)
                        {
                            curUnlockedTier = t;
                        }
                        else
                        {
                            break;
                        }
                    }
                    if (curUnlockedTier > highestUnlockedTier) highestUnlockedTier = curUnlockedTier;

                    double curSat = logCap > 0 ? (rawPassive / logCap).ToDouble() : 0.0;
                    int bestIdx = -1;
                    BigDouble bestScore = 0;

                    for (int i = 0; i < researches.Count; i++)
                    {
                        ResearchDefinition def = researches[i];
                        if (def.tier > curUnlockedTier || levels[i] >= def.maxLevel) continue;

                        BigDouble cost = def.baseCost * BigDouble.Pow(def.costFactor, levels[i]) / (1.0 + factors.theoryResearchDiscount);
                        if (cost <= energy)
                        {
                            double priorityWeight = 1.0;
                            if (def.target == ResearchTarget.ClickPower || def.target == ResearchTarget.CoolingCapacity || def.target == ResearchTarget.EmitterProductionSpeed)
                                priorityWeight = 2.5;
                            else if (curSat > 0.95 && (def.target == ResearchTarget.LogisticsCapacity || def.target == ResearchTarget.ProductionAndLogistics))
                                priorityWeight = 0.5;

                            BigDouble score = cost * priorityWeight;
                            if (bestIdx < 0 || score < bestScore)
                            {
                                bestScore = score;
                                bestIdx = i;
                            }
                        }
                    }

                    if (bestIdx >= 0)
                    {
                        ResearchDefinition boughtDef = researches[bestIdx];
                        BigDouble cost = boughtDef.baseCost * BigDouble.Pow(boughtDef.costFactor, levels[bestIdx]) / (1.0 + factors.theoryResearchDiscount);
                        energy -= cost;
                        levels[bestIdx]++;
                        boughtAny = true;
                    }
                }
            }

            if (!completed) allDone = false;
            totalSeconds += pTime;

            RefreshEquippedTheories(isZeroBonus, astrolabeLevel, simTheories, theoryStates, sortedTheoryIds, equippedTheoryIds);
            int exploredCount = 0;
            int colonizedCount = 0;
            bool whOpen = false;
            foreach (var st in sectorStates.Values)
            {
                if (st.isCompleted) exploredCount++;
                if (st.isColonized) colonizedCount++;
                if (st.isWormholeOpen) whOpen = true;
            }

            double totPillarLog10 = finalResLog10 + finalStaLog10 + finalThLog10;
            double resShare = totPillarLog10 > 1e-6 ? (100.0 * finalResLog10 / totPillarLog10) : 0.0;
            double staShare = totPillarLog10 > 1e-6 ? (100.0 * finalStaLog10 / totPillarLog10) : 0.0;
            double thShare = totPillarLog10 > 1e-6 ? (100.0 * finalThLog10 / totPillarLog10) : 0.0;

            string equippedSummary = equippedTheoryIds.Count == 0
                ? "-"
                : string.Join(", ", equippedTheoryIds.Select(id => $"{ShortenTheoryId(id)}L{theoryStates[id].level}"));

            planetResults.Add(new PlanetSimulationResult
            {
                planetIndex = pIdx + 1,
                planetName = string.IsNullOrEmpty(planet.planetName) ? $"Planet_{pIdx + 1}" : planet.planetName,
                durationMinutes = pTime / 60.0,
                maxTierReached = maxTier,
                highestUnlockedTier = highestUnlockedTier,
                peakSaturationPercent = peakSat * 100.0,
                finalSaturationPercent = finalSat * 100.0,
                peakTemperature = peakTemp,
                finalEmitters = emitters,
                finalEmitterCap = finalEmitterCap,
                finalIncomePerSec = finalIncome,
                finalPlanetValue = finalPlanetValue,
                requiredPlanetValue = finalReqValue,
                baseLog10 = finalBaseLog10,
                researchLog10 = finalResLog10,
                stationLog10 = finalStaLog10,
                theoriesLog10 = finalThLog10,
                totalPillarLog10 = totPillarLog10,
                researchSharePercent = resShare,
                stationSharePercent = staShare,
                theoriesSharePercent = thShare,
                ringStagesBuilt = ringLevel,
                dockLevel = dockLevel,
                vaultLevel = vaultLevel,
                astrolabeLevel = astrolabeLevel,
                condenserLevel = condenserLevel,
                sectorsExplored = exploredCount,
                sectorsColonized = colonizedCount,
                wormholeOpen = whOpen,
                iridiumBalance = iridium,
                iridiumEarnedFromScans = pIriScans,
                iridiumEarnedFromColonies = pIriColonies,
                iridiumEarnedFromAsteroids = pIriAsteroids,
                iridiumSpentRing = pIriSpentRing,
                iridiumSpentModules = pIriSpentModules,
                iridiumSpentTheories = pIriSpentTheories,
                iridiumSpentColonization = pIriSpentColonization,
                energySpentProbes = pEnergySpentProbes,
                probesCompleted = pProbesCompleted,
                equippedTheoriesSummary = equippedSummary,
                completed = completed
            });
        }

        double totalMinutes = totalSeconds / 60.0;
        double totalHours = totalMinutes / 60.0;
        PlanetSimulationResult p6 = planetResults.Count > 0 ? planetResults[planetResults.Count - 1] : default;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"=== SIMULAZIONE CAMPAGNA DINAMICA P1->P6 ({profile}, MainLoop={clampedHours:F2}h, TempoScale={tempoScale:F2}x) ===");
        sb.AppendLine($"Curva Monotona 80%: {(monoFailures.Count == 0 ? "OK" : "FAIL (" + monoFailures.Count + " violazioni)")} | Tutte completate: {allDone}");
        foreach (var pr in planetResults)
        {
            sb.AppendLine(
                $"P{pr.planetIndex} ({pr.planetName}): {pr.durationMinutes:F1}m | T{pr.maxTierReached}(UnlT{pr.highestUnlockedTier}) | " +
                $"Sat={pr.finalSaturationPercent:F0}%(Max={pr.peakSaturationPercent:F0}%) | " +
                $"R{pr.ringStagesBuilt}/40 D{pr.dockLevel}V{pr.vaultLevel}A{pr.astrolabeLevel}C{pr.condenserLevel} | {pr.sectorsExplored}E/{pr.sectorsColonized}C | " +
                $"Iri[S={pr.iridiumEarnedFromScans:N0} C={pr.iridiumEarnedFromColonies:N0} A={pr.iridiumEarnedFromAsteroids:N0}] | " +
                $"Pilastri: Ric={pr.researchSharePercent:F1}% Sta={pr.stationSharePercent:F1}% Teo={pr.theoriesSharePercent:F1}% | Eq=[{pr.equippedTheoriesSummary}] | Done={pr.completed}");
        }
        sb.AppendLine($"TOTALE CAMPAGNA: {totalMinutes:F1}m ({totalHours:F2}h) | Sonde={totalProbesCompleted}/{totalProbesLaunched} | WH={p6.wormholeOpen}");
        double totIriIn = totalIriScans + totalIriColonies + totalIriAsteroids;
        double totIriOut = totalIriSpentRing + totalIriSpentModules + totalIriSpentTheories + totalIriSpentColonization;
        sb.AppendLine($"BILANCIO IRIDIO: Entrate={totIriIn:N0} (Sonde={totalIriScans:N0}, Colonie={totalIriColonies:N0}, Asteroidi={totalIriAsteroids:N0}) | Uscite={totIriOut:N0} (Anello={totalIriSpentRing:N0}, Moduli={totalIriSpentModules:N0}, Teorie={totalIriSpentTheories:N0}, Colonizz={totalIriSpentColonization:N0}) | Saldo={iridium:N0}");
        if (planetResults.Count > 0)
        {
            sb.AppendLine(
                $"Ripartizione Finale P{p6.planetIndex} ({p6.planetName}, Target 40%/30%/30%): " +
                $"Ricerche={p6.researchLog10:F2} ({p6.researchSharePercent:F1}%) | " +
                $"Stazione={p6.stationLog10:F2} ({p6.stationSharePercent:F1}%) | " +
                $"Teorie={p6.theoriesLog10:F2} ({p6.theoriesSharePercent:F1}%) | " +
                $"TotPilastri={p6.totalPillarLog10:F2} (+Base={p6.baseLog10:F2} -> {p6.totalPillarLog10 + p6.baseLog10:F2} log10)");
        }
        if (!string.IsNullOrEmpty(p1Checkpoint60s))
        {
            sb.AppendLine($"Checkpoint Onboarding -> {p1Checkpoint60s}");
        }
        if (monoFailures.Count > 0)
        {
            sb.AppendLine("Violazioni Monotonia:");
            foreach (string f in monoFailures) sb.AppendLine(" - " + f);
        }

        return new CampaignSimulationResult
        {
            profile = profile,
            mainLoopTimeExpectedHours = clampedHours,
            totalMinutes = totalMinutes,
            totalHours = totalHours,
            allPlanetsCompleted = allDone,
            isCurveStrictlyMonotonic = monoFailures.Count == 0,
            monotonicityFailures = monoFailures,
            planets = planetResults,
            p6ResearchLog10 = p6.researchLog10,
            p6StationLog10 = p6.stationLog10,
            p6TheoriesLog10 = p6.theoriesLog10,
            p6TotalPillarLog10 = p6.totalPillarLog10,
            p6ResearchSharePercent = p6.researchSharePercent,
            p6StationSharePercent = p6.stationSharePercent,
            p6TheoriesSharePercent = p6.theoriesSharePercent,
            totalProbesLaunched = totalProbesLaunched,
            totalProbesCompleted = totalProbesCompleted,
            totalIridiumFromScans = totalIriScans,
            totalIridiumFromColonies = totalIriColonies,
            totalIridiumFromAsteroids = totalIriAsteroids,
            totalIridiumSpentRing = totalIriSpentRing,
            totalIridiumSpentModules = totalIriSpentModules,
            totalIridiumSpentTheories = totalIriSpentTheories,
            totalIridiumSpentColonization = totalIriSpentColonization,
            totalEnergySpentProbes = totalEnergySpentProbes,
            finalIridiumBalance = iridium,
            finalRingStages = ringLevel,
            finalDockLevel = dockLevel,
            finalVaultLevel = vaultLevel,
            finalAstrolabeLevel = astrolabeLevel,
            finalCondenserLevel = condenserLevel,
            finalSectorsExplored = p6.sectorsExplored,
            finalSectorsColonized = p6.sectorsColonized,
            finalWormholeOpen = p6.wormholeOpen,
            reportText = sb.ToString()
        };
    }

    public static List<string> CheckTierMonotonicity(IList<ResearchDefinition> researches)
    {
        var failures = new List<string>();
        if (researches == null || researches.Count == 0)
        {
            failures.Add("Nessuna ricerca trovata.");
            return failures;
        }

        for (int t = 2; t <= 14; t++)
        {
            var prevTier = researches.Where(r => r != null && r.tier == t - 1).ToList();
            var curTier = researches.Where(r => r != null && r.tier == t).ToList();
            if (prevTier.Count == 0 || curTier.Count == 0)
            {
                failures.Add($"Tier {t - 1} o Tier {t} vuoto.");
                continue;
            }

            BigDouble minCurBase = curTier[0].baseCost;
            foreach (var r in curTier)
            {
                if (r.baseCost < minCurBase) minCurBase = r.baseCost;
            }

            BigDouble minPrevBase = prevTier[0].baseCost;
            BigDouble maxPrev80 = 0;
            foreach (var r in prevTier)
            {
                if (r.baseCost < minPrevBase) minPrevBase = r.baseCost;
                int lv80 = Mathf.FloorToInt(r.maxLevel * 0.8f);
                BigDouble c80 = r.baseCost * BigDouble.Pow(r.costFactor, lv80);
                if (c80 > maxPrev80) maxPrev80 = c80;
            }

            if (minCurBase <= minPrevBase)
            {
                failures.Add($"T{t} minBase ({minCurBase.Mantissa:F2}e{minCurBase.Exponent}) <= T{t - 1} minBase ({minPrevBase.Mantissa:F2}e{minPrevBase.Exponent})");
            }
            if (minCurBase < maxPrev80)
            {
                failures.Add($"T{t} minBase ({minCurBase.Mantissa:F2}e{minCurBase.Exponent}) < T{t - 1} @80% ({maxPrev80.Mantissa:F2}e{maxPrev80.Exponent})");
            }
        }
        return failures;
    }

    public static void LogComparisonReportBatch()
    {
        Debug.Log(BuildComparisonReport());
        Debug.Log(RunCampaignSimulation(CampaignPlayerProfile.AveragePlayer, 6.0f).reportText);
        Debug.Log(RunCampaignSimulation(CampaignPlayerProfile.OptimisticStation, 6.0f).reportText);
        Debug.Log(RunCampaignSimulation(CampaignPlayerProfile.PureZeroBonus, 6.0f).reportText);
    }

    private static string BuildComparisonReport()
    {
        var rAvg3 = RunCampaignSimulation(CampaignPlayerProfile.AveragePlayer, 3.0f);
        var rAvg6 = RunCampaignSimulation(CampaignPlayerProfile.AveragePlayer, 6.0f);
        var rAvg12 = RunCampaignSimulation(CampaignPlayerProfile.AveragePlayer, 12.0f);
        var rOpt6 = RunCampaignSimulation(CampaignPlayerProfile.OptimisticStation, 6.0f);
        var rZero6 = RunCampaignSimulation(CampaignPlayerProfile.PureZeroBonus, 6.0f);

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("=== CONFRONTO PROPORZIONALITA' & BILANCIAMENTO (3 PILASTRI) ===");
        sb.AppendLine($"Average @ 3.0h  -> {rAvg3.totalMinutes:F1}m ({rAvg3.totalHours:F2}h) | Done={rAvg3.allPlanetsCompleted}");
        sb.AppendLine($"Average @ 6.0h  -> {rAvg6.totalMinutes:F1}m ({rAvg6.totalHours:F2}h) | Done={rAvg6.allPlanetsCompleted} | Sat=[{string.Join("%, ", rAvg6.planets.Select(p => $"{p.peakSaturationPercent:F0}"))}%]");
        sb.AppendLine($"  -> P6 Pilastri (Target 40%/30%/30%): Ric={rAvg6.p6ResearchLog10:F2} ({rAvg6.p6ResearchSharePercent:F1}%) | Sta={rAvg6.p6StationLog10:F2} ({rAvg6.p6StationSharePercent:F1}%) | Teo={rAvg6.p6TheoriesLog10:F2} ({rAvg6.p6TheoriesSharePercent:F1}%)");
        sb.AppendLine($"  -> Stazione/Sonde: Anello={rAvg6.finalRingStages}/40 | D{rAvg6.finalDockLevel} V{rAvg6.finalVaultLevel} A{rAvg6.finalAstrolabeLevel} C{rAvg6.finalCondenserLevel} | Settori={rAvg6.finalSectorsExplored}E/{rAvg6.finalSectorsColonized}C | Sonde={rAvg6.totalProbesCompleted}/{rAvg6.totalProbesLaunched} | WH={rAvg6.finalWormholeOpen}");
        sb.AppendLine($"  -> Iridio: Entrate={(rAvg6.totalIridiumFromScans + rAvg6.totalIridiumFromColonies + rAvg6.totalIridiumFromAsteroids):N0} (Sonde={rAvg6.totalIridiumFromScans:N0}, Colonie={rAvg6.totalIridiumFromColonies:N0}, Ast={rAvg6.totalIridiumFromAsteroids:N0}) | Uscite={(rAvg6.totalIridiumSpentRing + rAvg6.totalIridiumSpentModules + rAvg6.totalIridiumSpentTheories + rAvg6.totalIridiumSpentColonization):N0} (Ring={rAvg6.totalIridiumSpentRing:N0}, Mod={rAvg6.totalIridiumSpentModules:N0}, Teo={rAvg6.totalIridiumSpentTheories:N0}, Col={rAvg6.totalIridiumSpentColonization:N0}) | Saldo={rAvg6.finalIridiumBalance:N0}");
        sb.AppendLine($"Average @ 12.0h -> {rAvg12.totalMinutes:F1}m ({rAvg12.totalHours:F2}h) | Done={rAvg12.allPlanetsCompleted}");
        sb.AppendLine($"Optimistic @ 6.0h -> {rOpt6.totalMinutes:F1}m ({rOpt6.totalHours:F2}h) | Done={rOpt6.allPlanetsCompleted} | R{rOpt6.finalRingStages}/40 | P6 Pilastri: Ric={rOpt6.p6ResearchSharePercent:F1}% / Sta={rOpt6.p6StationSharePercent:F1}% / Teo={rOpt6.p6TheoriesSharePercent:F1}%");
        sb.AppendLine($"Pure 0-Bonus @ 6.0h -> {rZero6.totalMinutes:F1}m ({rZero6.totalHours:F2}h) | Done={rZero6.allPlanetsCompleted} (P6Done={(rZero6.planets.Count >= 6 && rZero6.planets[5].completed)})");
        sb.AppendLine($"Monotonia 80%: {(rAvg6.isCurveStrictlyMonotonic ? "OK" : "FAIL")}");
        return sb.ToString();
    }

    private static List<PlanetData> LoadSortedPlanets()
    {
        return Resources.LoadAll<PlanetData>("Planets")
            .Where(p => p != null)
            .OrderBy(p => p.requiredPlanetValue)
            .ToList();
    }

    private static List<SimSectorDef> LoadSimSectors(IList<SectorTargetSO> customSectors)
    {
        var result = new List<SimSectorDef>();
        IEnumerable<SectorTargetSO> source = (customSectors != null && customSectors.Count > 0)
            ? customSectors
            : Resources.LoadAll<SectorTargetSO>("Sectors/Universal");

        foreach (var sec in source)
        {
            if (sec == null || string.IsNullOrEmpty(sec.id)) continue;
            var def = new SimSectorDef
            {
                id = sec.id,
                tier = Mathf.Max(1, sec.tierDistanceLevel),
                celestialType = sec.celestialType,
                scanEnergyCost = BigDouble.TryParse(sec.fixedEnergyCost, out BigDouble sc) ? sc : (BigDouble)1000,
                colonizationEnergyCost = BigDouble.TryParse(sec.colonizationEnergyCost, out BigDouble cc) ? cc : (BigDouble)2000,
                durationSeconds = Mathf.Max(1, sec.durationSeconds),
                requiredScans = Mathf.Max(1, sec.requiredScans),
                requiredColonizationProbes = Mathf.Max(1, sec.GetEffectiveRequiredColonizationProbes()),
                minIridiumPerScan = Math.Max(0, sec.minIridiumPerScan),
                maxIridiumPerScan = Math.Max(0, sec.maxIridiumPerScan),
                colonizationIridiumCost = Math.Max(0, sec.GetColonizationIridiumCost()),
                colonyShipmentIntervalSeconds = Mathf.Max(1f, sec.GetColonyShipmentIntervalMinutes() * 60f),
                colonyShipmentIridiumAmount = Math.Max(1, sec.GetColonyShipmentIridiumAmount()),
                minDataDrops = Math.Max(0, sec.minDataDrops),
                maxDataDrops = Math.Max(0, sec.maxDataDrops)
            };

            if (sec.theoryPool != null)
            {
                for (int i = 0; i < sec.theoryPool.Count; i++)
                {
                    var item = sec.theoryPool[i];
                    if (item != null && item.theory != null && !string.IsNullOrEmpty(item.theory.id) && item.dropWeight > 0)
                    {
                        def.theoryPool.Add((item.theory.id, item.dropWeight));
                        def.totalPoolWeight += item.dropWeight;
                    }
                }
            }
            result.Add(def);
        }

        if (result.Count == 0)
        {
            var presets = MasterBalanceApplierTool.GetSectorPresets();
            for (int i = 0; i < presets.Length; i++)
            {
                var p = presets[i];
                int tier = 1;
                int tIdx = p.id.IndexOf("_T", StringComparison.Ordinal);
                if (tIdx >= 0 && tIdx + 2 < p.id.Length && char.IsDigit(p.id[tIdx + 2]))
                {
                    tier = p.id[tIdx + 2] - '0';
                }
                var def = new SimSectorDef
                {
                    id = p.id,
                    tier = tier,
                    celestialType = (p.id == "Sector_U_T5_01" || p.id == "Sector_U_T5_03") ? SectorCelestialType.RemoteStar : SectorCelestialType.StandardBody,
                    scanEnergyCost = BigDouble.TryParse(p.fixedEnergyCost, out BigDouble sc) ? sc : (BigDouble)1000,
                    colonizationEnergyCost = BigDouble.TryParse(p.colonizationEnergyCost, out BigDouble cc) ? cc : (BigDouble)2000,
                    durationSeconds = Math.Max(1, p.durationSeconds),
                    requiredScans = Math.Max(1, p.requiredScans),
                    requiredColonizationProbes = Math.Max(1, p.requiredColonizationProbes),
                    minIridiumPerScan = Math.Max(0, p.minIridiumPerScan),
                    maxIridiumPerScan = Math.Max(0, p.maxIridiumPerScan),
                    colonizationIridiumCost = Math.Max(0, p.colonizationIridiumCost),
                    colonyShipmentIntervalSeconds = 600f,
                    colonyShipmentIridiumAmount = Math.Max(1, p.colonyShipmentIridiumAmount),
                    minDataDrops = Math.Max(0, p.minDataDrops),
                    maxDataDrops = Math.Max(0, p.maxDataDrops)
                };
                if (p.theoryPool != null)
                {
                    for (int j = 0; j < p.theoryPool.Length; j++)
                    {
                        var tp = p.theoryPool[j];
                        if (!string.IsNullOrEmpty(tp.theoryId) && tp.weight > 0)
                        {
                            def.theoryPool.Add((tp.theoryId, tp.weight));
                            def.totalPoolWeight += tp.weight;
                        }
                    }
                }
                result.Add(def);
            }
        }

        result.Sort((a, b) =>
        {
            int cmp = a.tier.CompareTo(b.tier);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.id, b.id);
        });
        return result;
    }

    private static Dictionary<string, SimTheoryDef> LoadSimTheories(IList<PhysicalTheorySO> customTheories)
    {
        var map = new Dictionary<string, SimTheoryDef>(StringComparer.Ordinal);
        IEnumerable<PhysicalTheorySO> source = (customTheories != null && customTheories.Count > 0)
            ? customTheories
            : Resources.LoadAll<PhysicalTheorySO>("Physical_Theory");

        foreach (var th in source)
        {
            if (th == null || string.IsNullOrEmpty(th.id)) continue;
            map[th.id] = new SimTheoryDef
            {
                id = th.id,
                bonusType = th.bonusType,
                rarity = th.rarity,
                baseDataRequired = Math.Max(1, th.baseDataRequired),
                baseIridiumCost = Math.Max(0, th.baseIridiumCost),
                baseBonusValue = th.baseBonusValue,
                bonusPerLevel = th.bonusPerLevel
            };
        }

        if (map.Count == 0)
        {
            var presets = MasterBalanceApplierTool.GetTheoryPresets();
            for (int i = 0; i < presets.Length; i++)
            {
                var p = presets[i];
                map[p.id] = new SimTheoryDef
                {
                    id = p.id,
                    bonusType = p.bonusType,
                    rarity = p.rarity,
                    baseDataRequired = Math.Max(1, p.baseDataRequired),
                    baseIridiumCost = Math.Max(0, p.baseIridiumCost),
                    baseBonusValue = p.baseBonusValue,
                    bonusPerLevel = p.bonusPerLevel
                };
            }
        }

        return map;
    }

    private static bool IsProgressionTheoryType(TheoryBonusType type)
    {
        return type == TheoryBonusType.GlobalIncome
            || type == TheoryBonusType.LogisticsCap
            || type == TheoryBonusType.EmitterCap
            || type == TheoryBonusType.ResearchCostDiscount
            || type == TheoryBonusType.SpacecraftAndTravelDiscount;
    }

    private static double GetTheoryPowerScore(SimTheoryDef th, int level)
    {
        if (th == null) return 0.0;
        int lv = Mathf.Clamp(level, 1, PhysicalTheorySO.MAX_LEVEL);
        double val = th.GetBonusAtLevel(lv);
        switch (th.bonusType)
        {
            case TheoryBonusType.GlobalIncome:
            case TheoryBonusType.LogisticsCap:
            case TheoryBonusType.EmitterCap:
            case TheoryBonusType.SpacecraftAndTravelDiscount:
                return Math.Log10(Math.Max(1.0, 1.0 + val));
            case TheoryBonusType.ResearchCostDiscount:
                return Math.Log10(Math.Max(1.0, 1.0 + val)) * 0.9;
            case TheoryBonusType.EmitterGrowthSpeed:
                return 0.05 + 0.02 * lv;
            case TheoryBonusType.CoolingDissipationBonus:
                return 0.04 + 0.01 * lv;
            default:
                return 0.001;
        }
    }

    private static void RefreshEquippedTheories(
        bool isZeroBonus,
        int astrolabeLevel,
        Dictionary<string, SimTheoryDef> theories,
        Dictionary<string, SimTheoryState> states,
        List<string> sortedIds,
        List<string> equippedOut)
    {
        equippedOut.Clear();
        if (isZeroBonus || astrolabeLevel <= 0) return;

        int maxSlots = Mathf.Clamp(astrolabeLevel, 0, DroneManager.MAX_ACTIVE_THEORY_SLOTS);
        var owned = new List<string>();
        for (int i = 0; i < sortedIds.Count; i++)
        {
            string id = sortedIds[i];
            if (states[id].level > 0) owned.Add(id);
        }

        owned.Sort((a, b) =>
        {
            double sa = GetTheoryPowerScore(theories[a], states[a].level);
            double sb = GetTheoryPowerScore(theories[b], states[b].level);
            int cmp = sb.CompareTo(sa);
            return cmp != 0 ? cmp : string.CompareOrdinal(a, b);
        });

        var usedTypes = new HashSet<TheoryBonusType>();
        for (int i = 0; i < owned.Count && equippedOut.Count < maxSlots; i++)
        {
            string id = owned[i];
            TheoryBonusType tp = theories[id].bonusType;
            if (usedTypes.Add(tp))
            {
                equippedOut.Add(id);
            }
        }
        for (int i = 0; i < owned.Count && equippedOut.Count < maxSlots; i++)
        {
            string id = owned[i];
            if (!equippedOut.Contains(id)) equippedOut.Add(id);
        }
    }

    private static ProfileFactors ComputeTheoryFactors(
        List<string> equippedIds,
        Dictionary<string, SimTheoryDef> theories,
        Dictionary<string, SimTheoryState> states,
        double buttonDutyCycle)
    {
        var f = new ProfileFactors { buttonDutyCycle = buttonDutyCycle };
        for (int i = 0; i < equippedIds.Count; i++)
        {
            string id = equippedIds[i];
            SimTheoryDef th = theories[id];
            int lv = Mathf.Clamp(states[id].level, 1, PhysicalTheorySO.MAX_LEVEL);
            double bonus = th.GetBonusAtLevel(lv);
            switch (th.bonusType)
            {
                case TheoryBonusType.GlobalIncome: f.theoryIncome += bonus; break;
                case TheoryBonusType.LogisticsCap: f.theoryLogistics += bonus; break;
                case TheoryBonusType.EmitterCap: f.theoryEmitterCap += bonus; break;
                case TheoryBonusType.EmitterGrowthSpeed: f.theoryEmitterGrowth += bonus; break;
                case TheoryBonusType.ResearchCostDiscount: f.theoryResearchDiscount += bonus; break;
                case TheoryBonusType.SpacecraftAndTravelDiscount: f.theoryTravelDiscount += bonus; break;
                case TheoryBonusType.TapEfficiency: f.theoryTapEfficiency += bonus; break;
                case TheoryBonusType.CoolingDissipationBonus: f.theoryCooling += bonus; break;
                case TheoryBonusType.DroneCostDiscount: f.theoryDroneDiscount += bonus; break;
                case TheoryBonusType.ProbeDuration: f.theoryProbeDuration += bonus; break;
                case TheoryBonusType.ProbeReward: f.theoryProbeReward += bonus; break;
                case TheoryBonusType.AsteroidFrequency: f.theoryAsteroidFrequency += bonus; break;
                case TheoryBonusType.AsteroidIridiumReward: f.theoryAsteroidReward += bonus; break;
            }
        }
        return f;
    }

    private static void UpgradeProgressionTheories(
        Dictionary<string, SimTheoryDef> theories,
        Dictionary<string, SimTheoryState> states,
        List<string> sortedIds,
        ref double iridium,
        ref double totalIriSpentTheories,
        ref double planetIriSpentTheories)
    {
        var candidates = new List<string>();
        for (int i = 0; i < sortedIds.Count; i++)
        {
            string id = sortedIds[i];
            TheoryBonusType tp = theories[id].bonusType;
            if (IsProgressionTheoryType(tp) || tp == TheoryBonusType.EmitterGrowthSpeed || tp == TheoryBonusType.CoolingDissipationBonus)
            {
                if (states[id].level < PhysicalTheorySO.MAX_LEVEL) candidates.Add(id);
            }
        }

        candidates.Sort((a, b) =>
        {
            double sa = GetTheoryPowerScore(theories[a], states[a].level + 1);
            double sb = GetTheoryPowerScore(theories[b], states[b].level + 1);
            int cmp = sb.CompareTo(sa);
            return cmp != 0 ? cmp : string.CompareOrdinal(a, b);
        });

        for (int i = 0; i < candidates.Count; i++)
        {
            string id = candidates[i];
            SimTheoryDef th = theories[id];
            SimTheoryState st = states[id];
            while (st.level < PhysicalTheorySO.MAX_LEVEL)
            {
                double reqData = th.baseDataRequired * (st.level + 1);
                double reqIri = th.baseIridiumCost * (st.level + 1);
                if (st.accumulatedData >= reqData && iridium >= reqIri)
                {
                    st.accumulatedData -= reqData;
                    iridium -= reqIri;
                    totalIriSpentTheories += reqIri;
                    planetIriSpentTheories += reqIri;
                    st.level++;
                }
                else
                {
                    break;
                }
            }
        }
    }

    private static void PurchaseStationUpgrades(
        ref double iridium,
        ref int ringLevel,
        ref int dockLevel,
        ref int vaultLevel,
        ref int astrolabeLevel,
        ref int condenserLevel,
        ref double totalIriSpentRing,
        ref double planetIriSpentRing,
        ref double totalIriSpentModules,
        ref double planetIriSpentModules)
    {
        // Costi reali sincronizzati con OrbitalStationManager & OrbitalMegastructureManager
        const double dockLv2 = 75.0, dockLv3 = 350.0;
        const double vaultLv2 = 50.0, vaultLv3 = 150.0, vaultLv4 = 450.0, vaultLv5 = 1200.0;
        const double astroLv2 = 80.0, astroLv3 = 220.0, astroLv4 = 600.0, astroLv5 = 1600.0;
        const double condLv2 = 60.0, condLv3 = 180.0, condLv4 = 500.0, condLv5 = 1500.0;

        while (true)
        {
            bool bought = false;
            if (dockLevel < 2 && iridium >= dockLv2)
            {
                iridium -= dockLv2; totalIriSpentModules += dockLv2; planetIriSpentModules += dockLv2; dockLevel = 2; bought = true;
            }
            else if (vaultLevel < 2 && iridium >= vaultLv2)
            {
                iridium -= vaultLv2; totalIriSpentModules += vaultLv2; planetIriSpentModules += vaultLv2; vaultLevel = 2; bought = true;
            }
            else if (astrolabeLevel < 2 && iridium >= astroLv2)
            {
                iridium -= astroLv2; totalIriSpentModules += astroLv2; planetIriSpentModules += astroLv2; astrolabeLevel = 2; bought = true;
            }
            else if (dockLevel < 3 && iridium >= dockLv3 && ringLevel >= 5)
            {
                iridium -= dockLv3; totalIriSpentModules += dockLv3; planetIriSpentModules += dockLv3; dockLevel = 3; bought = true;
            }
            else if (vaultLevel < 3 && iridium >= vaultLv3 && ringLevel >= 5)
            {
                iridium -= vaultLv3; totalIriSpentModules += vaultLv3; planetIriSpentModules += vaultLv3; vaultLevel = 3; bought = true;
            }
            else if (condenserLevel < 2 && iridium >= condLv2 && ringLevel >= 5)
            {
                iridium -= condLv2; totalIriSpentModules += condLv2; planetIriSpentModules += condLv2; condenserLevel = 2; bought = true;
            }
            else if (astrolabeLevel < 3 && iridium >= astroLv3 && ringLevel >= 8)
            {
                iridium -= astroLv3; totalIriSpentModules += astroLv3; planetIriSpentModules += astroLv3; astrolabeLevel = 3; bought = true;
            }
            else if (vaultLevel < 4 && iridium >= vaultLv4 && ringLevel >= 12)
            {
                iridium -= vaultLv4; totalIriSpentModules += vaultLv4; planetIriSpentModules += vaultLv4; vaultLevel = 4; bought = true;
            }
            else if (astrolabeLevel < 4 && iridium >= astroLv4 && ringLevel >= 12)
            {
                iridium -= astroLv4; totalIriSpentModules += astroLv4; planetIriSpentModules += astroLv4; astrolabeLevel = 4; bought = true;
            }
            else if (condenserLevel < 3 && iridium >= condLv3 && ringLevel >= 12)
            {
                iridium -= condLv3; totalIriSpentModules += condLv3; planetIriSpentModules += condLv3; condenserLevel = 3; bought = true;
            }
            else if (vaultLevel < 5 && iridium >= vaultLv5 && ringLevel >= 18)
            {
                iridium -= vaultLv5; totalIriSpentModules += vaultLv5; planetIriSpentModules += vaultLv5; vaultLevel = 5; bought = true;
            }
            else if (astrolabeLevel < 5 && iridium >= astroLv5 && ringLevel >= 18)
            {
                iridium -= astroLv5; totalIriSpentModules += astroLv5; planetIriSpentModules += astroLv5; astrolabeLevel = 5; bought = true;
            }
            else if (condenserLevel < 4 && iridium >= condLv4 && ringLevel >= 18)
            {
                iridium -= condLv4; totalIriSpentModules += condLv4; planetIriSpentModules += condLv4; condenserLevel = 4; bought = true;
            }
            else if (condenserLevel < 5 && iridium >= condLv5 && ringLevel >= 24)
            {
                iridium -= condLv5; totalIriSpentModules += condLv5; planetIriSpentModules += condLv5; condenserLevel = 5; bought = true;
            }
            else if (ringLevel >= 1 && ringLevel < OrbitalMegastructureManager.DefaultTotalRingStages)
            {
                string costStr = OrbitalMegastructureManager.GetDefaultStageCostString(ringLevel);
                if (double.TryParse(costStr, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double cost) && cost > 0.0 && iridium >= cost)
                {
                    iridium -= cost;
                    totalIriSpentRing += cost;
                    planetIriSpentRing += cost;
                    ringLevel++;
                    bought = true;
                }
            }

            if (!bought) break;
        }
    }

    private static bool IsSimTierUnlocked(int tier, List<SimSectorDef> sectors, Dictionary<string, SimSectorState> states)
    {
        if (tier <= 1) return true;
        for (int t = 1; t < tier; t++)
        {
            int total = 0;
            int done = 0;
            for (int i = 0; i < sectors.Count; i++)
            {
                if (sectors[i].tier != t) continue;
                total++;
                if (states[sectors[i].id].isCompleted) done++;
            }
            if (total <= 0 || done * 5 < total * 4) return false;
        }
        return true;
    }

    private static bool IsAnyWormholeOpen(Dictionary<string, SimSectorState> states)
    {
        foreach (var st in states.Values)
        {
            if (st.isWormholeOpen) return true;
        }
        return false;
    }

    private static bool IsPlanetSectorRequirementMet(bool isZeroBonus, int planetIdx, List<SimSectorDef> sectors, Dictionary<string, SimSectorState> states)
    {
        if (isZeroBonus || sectors == null || sectors.Count == 0) return true;
        int reqTier = planetIdx <= 1 ? 0 : (planetIdx == 2 ? 3 : (planetIdx == 3 ? 4 : 5));
        if (reqTier <= 0) return true;
        for (int i = 0; i < sectors.Count; i++)
        {
            if (sectors[i].tier == reqTier && states[sectors[i].id].isCompleted) return true;
        }
        return false;
    }

    private static bool IsPlanetStationPrerequisiteMet(bool isZeroBonus, int planetIdx, int ringLevel)
    {
        if (isZeroBonus || planetIdx > 0) return true;
        return ringLevel >= 1;
    }

    private static bool TrySelectNextProbeMission(
        List<SimSectorDef> sectors,
        Dictionary<string, SimSectorState> sectorStates,
        Dictionary<string, SimTheoryDef> theories,
        Dictionary<string, SimTheoryState> theoryStates,
        List<string> equippedTheoryIds,
        BigDouble currentEnergy,
        double currentIridium,
        double droneCostDiscount,
        out SimSectorDef chosenSector,
        out SimMissionType chosenType,
        out BigDouble chosenEnergyCost,
        out double chosenIridiumCost)
    {
        chosenSector = null;
        chosenType = SimMissionType.Exploration;
        chosenEnergyCost = 0;
        chosenIridiumCost = 0.0;
        double discDiv = 1.0 + Math.Max(0.0, droneCostDiscount);

        // 1. Esplora il settore sbloccato piu' avanzato non ancora completato
        for (int i = sectors.Count - 1; i >= 0; i--)
        {
            SimSectorDef sec = sectors[i];
            if (!IsSimTierUnlocked(sec.tier, sectors, sectorStates)) continue;
            if (sectorStates[sec.id].isCompleted) continue;
            BigDouble cost = sec.scanEnergyCost / discDiv;
            if (cost <= currentEnergy)
            {
                chosenSector = sec;
                chosenType = SimMissionType.Exploration;
                chosenEnergyCost = cost;
                chosenIridiumCost = 0.0;
                return true;
            }
        }

        // 2. Colonizza il settore esplorato piu' avanzato non ancora colonia
        for (int i = sectors.Count - 1; i >= 0; i--)
        {
            SimSectorDef sec = sectors[i];
            if (!IsSimTierUnlocked(sec.tier, sectors, sectorStates)) continue;
            SimSectorState st = sectorStates[sec.id];
            if (!st.isCompleted || st.isColonized) continue;
            BigDouble cost = sec.colonizationEnergyCost;
            if (cost <= currentEnergy && currentIridium >= sec.colonizationIridiumCost)
            {
                chosenSector = sec;
                chosenType = SimMissionType.Colonization;
                chosenEnergyCost = cost;
                chosenIridiumCost = sec.colonizationIridiumCost;
                return true;
            }
        }

        // 3. Ricerca sul settore colonizzato con il maggiore guadagno marginale in log10 per le teorie di progressione
        double bestGain = 0.0;
        for (int i = sectors.Count - 1; i >= 0; i--)
        {
            SimSectorDef sec = sectors[i];
            if (!IsSimTierUnlocked(sec.tier, sectors, sectorStates)) continue;
            if (!sectorStates[sec.id].isColonized) continue;
            BigDouble cost = sec.scanEnergyCost / discDiv;
            if (cost > currentEnergy) continue;

            double sectorBestGain = 0.0;
            for (int j = 0; j < sec.theoryPool.Count; j++)
            {
                string tid = sec.theoryPool[j].theoryId;
                if (!theories.TryGetValue(tid, out SimTheoryDef th)) continue;
                if (!IsProgressionTheoryType(th.bonusType)) continue;
                int lv = theoryStates[tid].level;
                if (lv >= PhysicalTheorySO.MAX_LEVEL) continue;

                double curEquippedBest = 0.0;
                for (int e = 0; e < equippedTheoryIds.Count; e++)
                {
                    string eid = equippedTheoryIds[e];
                    if (theories[eid].bonusType == th.bonusType)
                    {
                        double score = GetTheoryPowerScore(theories[eid], theoryStates[eid].level);
                        if (score > curEquippedBest) curEquippedBest = score;
                    }
                }
                double gain = Math.Max(0.0, GetTheoryPowerScore(th, lv + 1) - curEquippedBest);
                if (gain > sectorBestGain) sectorBestGain = gain;
            }

            if (sectorBestGain > bestGain)
            {
                bestGain = sectorBestGain;
                chosenSector = sec;
                chosenType = SimMissionType.Research;
                chosenEnergyCost = cost;
                chosenIridiumCost = 0.0;
            }
        }

        return chosenSector != null;
    }

    private static string ShortenTheoryId(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        return id
            .Replace("Theory_", "")
            .Replace("Research_cost_discount_", "ResD_")
            .Replace("Spacecraft_Discount_", "SpD_")
            .Replace("Emitter_Cap_", "EC_")
            .Replace("Emitter_Growth_", "EG_")
            .Replace("Income_", "In_")
            .Replace("Logistic_", "Lg_");
    }

    // --- LOGICA CORE DI SIMULAZIONE PLAYMODE ---
    private void SimulateTime(double totalSeconds)
    {
        float step = totalSeconds <= 60 ? 1f : simulationStepSeconds;
        int steps = Mathf.CeilToInt((float)totalSeconds / step);
        int startUpgrades = CountTotalUpgrades();
        double simEmitterAccumulator = 0;

        for (int i = 0; i < steps; i++)
        {
            BigDouble income = GameManager.Instance.EffectiveIncomePerSec * step;
            GameManager.Instance.AddEnergy(income);

            if (GameManager.Instance.EmitterCount < GameManager.Instance.EmitterCap)
            {
                double growth = GameManager.Instance.EmitterAutoGrowthSpeed * step;
                simEmitterAccumulator += growth;
                if (simEmitterAccumulator >= 1.0)
                {
                    int toSpawn = (int)simEmitterAccumulator;
                    int space = GameManager.Instance.EmitterCap - GameManager.Instance.EmitterCount;
                    int actual = Mathf.Min(toSpawn, space);
                    if (actual > 0) GameManager.Instance.AddInstantEmitters(actual);
                    simEmitterAccumulator -= toSpawn;
                }
            }

            if (autoBuyUpgrades) BuyUpgrades();
        }

        _totalSimulatedSeconds += totalSeconds;
        GameManager.Instance.ForceUIUpdate();
        RecordDataLog((float)totalSeconds, CountTotalUpgrades() - startUpgrades);
    }

    private int CountTotalUpgrades()
    {
        int total = 0;
        if (ResearchManager.Instance == null || ResearchManager.Instance.allResearches == null) return 0;
        foreach (var r in ResearchManager.Instance.allResearches)
        {
            if (r != null) total += r.currentLevel;
        }
        return total;
    }

    private int BuyUpgrades()
    {
        int bought = 0;
        if (ResearchManager.Instance == null || ResearchManager.Instance.allResearches == null) return 0;

        foreach (var item in ResearchManager.Instance.allResearches)
        {
            if (item == null || item.IsMaxed()) continue;
            if (!ResearchManager.Instance.IsTierUnlocked(item.tier)) continue;
            if (GameManager.Instance.CurrentEnergy >= item.GetCost())
            {
                GameManager.Instance.TrySpend(item.GetCost());
                item.currentLevel++;
                bought++;
                ResearchManager.Instance.RecalculateAllResearches();
            }
        }
        return bought;
    }

    private void RecordDataLog(float secondsSkipped, int upgradesBought)
    {
        if (_reportLog.Count == 0)
        {
            _reportLog.Add("Time_Total_Sec;Time_Formatted;Planet_Index;Energy;Income_Net;Income_Raw;Logistics_Cap;Emitters;Upgrades_Bought_In_Step;Current_Nodes;Potential_Nodes;Planet_Value;Planet_Req");
        }

        var gm = GameManager.Instance;
        BigDouble planetVal = 0;
        BigDouble planetReq = 0;
        int currentPlanet = 1;

        if (PlanetManager.Instance != null)
        {
            currentPlanet = PlanetManager.Instance.currentPlanetIndex + 1;
            planetVal = PlanetManager.Instance.CalculatePlanetValue();
            var pData = PlanetManager.Instance.GetCurrentPlanetData();
            if (pData != null) planetReq = pData.GetRequiredPlanetValue();
        }

        string line = string.Format("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};{10};{11};{12}",
            _totalSimulatedSeconds,
            FormatTime(_totalSimulatedSeconds),
            currentPlanet,
            FormatNumber(gm.CurrentEnergy),
            FormatNumber(gm.EffectiveIncomePerSec),
            FormatNumber(gm.RawProductionRate),
            FormatNumber(gm.LogisticsCap),
            gm.EmitterCount,
            upgradesBought,
            FormatNumber(gm.ScientificNodes),
            FormatNumber(gm.CalculatePotentialNodes()),
            FormatNumber(planetVal),
            FormatNumber(planetReq)
        );

        _reportLog.Add(line);
    }

    private void CopyToClipboard()
    {
        StringBuilder sb = new StringBuilder();
        foreach (var line in _reportLog) sb.AppendLine(line);
        GUIUtility.systemCopyBuffer = sb.ToString();
        Debug.Log("Report copiato negli appunti! Incollalo in Excel/Sheets.");
    }

    private string FormatNumber(BigDouble number)
    {
        return NumberFormatter.Format(number);
    }

    private string FormatTime(double totalSeconds)
    {
        int days = (int)(totalSeconds / 86400);
        int hours = (int)((totalSeconds % 86400) / 3600);
        int mins = (int)((totalSeconds % 3600) / 60);
        return $"{days}d {hours}h {mins}m";
    }
}
