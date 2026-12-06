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
        public double peakSaturationPercent;
        public float peakTemperature;
        public int finalEmitters;
        public int finalEmitterCap;
        public BigDouble finalIncomePerSec;
        public BigDouble finalPlanetValue;
        public BigDouble requiredPlanetValue;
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
        public string reportText;
    }

    private struct ProfileFactors
    {
        public double stationMult;
        public double theoryIncome;
        public double theoryResearchDiscount;
        public double theoryTravelDiscount;
        public double theoryLogistics;
        public double buttonDutyCycle;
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
        IList<PlanetData> customPlanets = null)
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

        List<string> monoFailures = CheckTierMonotonicity(researches);
        var planetResults = new List<PlanetSimulationResult>(planets.Count);
        double totalSeconds = 0.0;
        bool allDone = planets.Count > 0;

        // Passo temporale adattivo: dt * tempoScale = 5.0s costanti su tutto il range [0.25h, 48.0h] per invarianza esatta
        double dt = 5.0 / tempoScale;
        double maxPlanetSimSeconds = (12.0 * 3600.0) / tempoScale;

        for (int pIdx = 0; pIdx < planets.Count; pIdx++)
        {
            PlanetData planet = planets[pIdx];
            ProfileFactors factors = GetProfileFactors(profile, pIdx);

            int[] levels = new int[researches.Count];
            BigDouble energy = new BigDouble(0);
            int emitters = 1; // Planet 1 starts at 0 in PlayMode tutorial (first click/tap adds 1), Planets 2..6 start at 1
            double emitterAccumulator = 0.0;
            float temp = 0f;
            double pTime = 0.0;
            double peakSat = 0.0;
            float peakTemp = 0f;
            int maxTier = 1;
            bool completed = false;

            BigDouble planetMult = planet.productionMultiplier > 0 ? planet.productionMultiplier : (BigDouble)1;
            BigDouble balanceFactor = planet.balanceFactor > 0 ? planet.balanceFactor : (BigDouble)1;
            BigDouble reqValue = planet.requiredPlanetValue / (1.0 + factors.theoryTravelDiscount);

            BigDouble finalIncome = 0;
            BigDouble finalPlanetValue = 0;
            int finalEmitterCap = 1;

            while (pTime < maxPlanetSimSeconds)
            {
                BigDouble resMult = 1;
                BigDouble logMult = 1;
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
                    else if (def.type == ResearchType.Additive)
                    {
                        double totalAdd = def.bonusValue * lv;
                        if (def.target == ResearchTarget.EmitterMaxCap) capBonus += (int)totalAdd;
                        else if (def.target == ResearchTarget.EmitterProductionSpeed) speedBonus += totalAdd;
                        else if (def.target == ResearchTarget.ClickPower) clickBonus += (float)totalAdd;
                        else if (def.target == ResearchTarget.CoolingCapacity) coolBonus += (float)totalAdd;
                    }
                }

                int emitterCap = 1 + capBonus;
                finalEmitterCap = emitterCap;

                BigDouble rawPassive = emitters * 0.01 * resMult * planetMult * (1.0 + factors.theoryIncome) * factors.stationMult * tempoScale;
                BigDouble logCap = 4.0 * logMult * planetMult * (1.0 + factors.theoryLogistics) * tempoScale;

                double sat = logCap > 0 ? (rawPassive / logCap).ToDouble() : 0.0;
                if (sat > peakSat) peakSat = sat;

                float thermalEff = Mathf.Lerp(1.0f, 0.05f, Mathf.Clamp01(temp));
                float overload = (rawPassive > logCap) ? Mathf.Min(5.0f, Mathf.Max(0f, (float)(sat - 1.0))) : 0f;
                float qIn = overload * 0.0040f * thermalEff;
                float qOut = 0.0020f + coolBonus;
                temp = Mathf.Clamp01(temp + (qIn - qOut) * (float)dt);
                if (temp > peakTemp) peakTemp = temp;
                thermalEff = Mathf.Lerp(1.0f, 0.05f, temp);

                double avgButtonMult = 1.0 + factors.buttonDutyCycle * ((3.0 + clickBonus) - 1.0);
                BigDouble effIncome = BigDouble.Min(rawPassive * avgButtonMult, logCap * avgButtonMult) * thermalEff;
                BigDouble nomStable = BigDouble.Min(rawPassive, logCap) / tempoScale;
                BigDouble currentPlanetValue = nomStable * emitterCap * balanceFactor;

                finalIncome = effIncome;
                finalPlanetValue = currentPlanetValue;

                if (currentPlanetValue >= reqValue)
                {
                    completed = true;
                    break;
                }

                energy += effIncome * dt;
                pTime += dt;

                if (emitters < emitterCap)
                {
                    double growthSpeed = (0.5 + speedBonus) * tempoScale;
                    emitterAccumulator += growthSpeed * dt;
                    if (emitterAccumulator >= 1.0)
                    {
                        int add = Math.Min((int)emitterAccumulator, emitterCap - emitters);
                        emitters += add;
                        emitterAccumulator -= add;
                    }
                }

                bool boughtAny = true;
                while (boughtAny)
                {
                    boughtAny = false;
                    int totalUpgrades = 0;
                    for (int i = 0; i < levels.Length; i++) totalUpgrades += levels[i];

                    int highestUnlockedTier = 1;
                    for (int t = 2; t <= 14; t++)
                    {
                        if (!reqMap.TryGetValue(t, out int reqCount) || totalUpgrades >= reqCount)
                        {
                            highestUnlockedTier = t;
                        }
                        else
                        {
                            break;
                        }
                    }

                    double curSat = logCap > 0 ? (rawPassive / logCap).ToDouble() : 0.0;
                    int bestIdx = -1;
                    BigDouble bestScore = 0;

                    for (int i = 0; i < researches.Count; i++)
                    {
                        ResearchDefinition def = researches[i];
                        if (def.tier > highestUnlockedTier || levels[i] >= def.maxLevel) continue;

                        BigDouble cost = def.baseCost * BigDouble.Pow(def.costFactor, levels[i]) / (1.0 + factors.theoryResearchDiscount);
                        if (cost <= energy)
                        {
                            double priorityWeight = 1.0;
                            if (def.target == ResearchTarget.ClickPower || def.target == ResearchTarget.CoolingCapacity || def.target == ResearchTarget.EmitterProductionSpeed)
                                priorityWeight = 2.5;
                            else if (curSat > 0.95 && def.target == ResearchTarget.LogisticsCapacity)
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

            planetResults.Add(new PlanetSimulationResult
            {
                planetIndex = pIdx + 1,
                planetName = string.IsNullOrEmpty(planet.planetName) ? $"Planet_{pIdx + 1}" : planet.planetName,
                durationMinutes = pTime / 60.0,
                maxTierReached = maxTier,
                peakSaturationPercent = peakSat * 100.0,
                peakTemperature = peakTemp,
                finalEmitters = emitters,
                finalEmitterCap = finalEmitterCap,
                finalIncomePerSec = finalIncome,
                finalPlanetValue = finalPlanetValue,
                requiredPlanetValue = reqValue,
                completed = completed
            });
        }

        double totalMinutes = totalSeconds / 60.0;
        double totalHours = totalMinutes / 60.0;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"=== SIMULAZIONE CAMPAGNA P1->P6 ({profile}, MainLoop={clampedHours:F2}h, TempoScale={tempoScale:F2}x) ===");
        sb.AppendLine($"Curva Monotona 80%: {(monoFailures.Count == 0 ? "OK" : "FAIL (" + monoFailures.Count + " violazioni)")} | Tutte completate: {allDone}");
        foreach (var pr in planetResults)
        {
            sb.AppendLine(
                $"P{pr.planetIndex} ({pr.planetName}): {pr.durationMinutes:F1}m | MaxTier=T{pr.maxTierReached} | " +
                $"SatMax={pr.peakSaturationPercent:F0}% | Emit={pr.finalEmitters}/{pr.finalEmitterCap} | Done={pr.completed}");
        }
        sb.AppendLine($"TOTALE CAMPAGNA: {totalMinutes:F1}m ({totalHours:F2}h)");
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

    private static string BuildComparisonReport()
    {
        var rAvg3 = RunCampaignSimulation(CampaignPlayerProfile.AveragePlayer, 3.0f);
        var rAvg6 = RunCampaignSimulation(CampaignPlayerProfile.AveragePlayer, 6.0f);
        var rAvg12 = RunCampaignSimulation(CampaignPlayerProfile.AveragePlayer, 12.0f);
        var rZero6 = RunCampaignSimulation(CampaignPlayerProfile.PureZeroBonus, 6.0f);

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("=== CONFRONTO PROPORZIONALITA' & BILANCIAMENTO ===");
        sb.AppendLine($"Average @ 3.0h  -> {rAvg3.totalMinutes:F1}m ({rAvg3.totalHours:F2}h)");
        sb.AppendLine($"Average @ 6.0h  -> {rAvg6.totalMinutes:F1}m ({rAvg6.totalHours:F2}h) | Sat=[{string.Join("%, ", rAvg6.planets.Select(p => $"{p.peakSaturationPercent:F0}"))}%]");
        sb.AppendLine($"Average @ 12.0h -> {rAvg12.totalMinutes:F1}m ({rAvg12.totalHours:F2}h)");
        sb.AppendLine($"Pure 0-Bonus @ 6.0h -> {rZero6.totalMinutes:F1}m ({rZero6.totalHours:F2}h)");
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

    private static ProfileFactors GetProfileFactors(CampaignPlayerProfile profile, int planetIdx)
    {
        if (profile == CampaignPlayerProfile.PureZeroBonus)
        {
            return new ProfileFactors { stationMult = 1.0, theoryIncome = 0.0, theoryResearchDiscount = 0.0, theoryTravelDiscount = 0.0, theoryLogistics = 0.0, buttonDutyCycle = 0.0 };
        }

        if (profile == CampaignPlayerProfile.OptimisticStation)
        {
            switch (planetIdx)
            {
                case 0: return new ProfileFactors { stationMult = 1.00, theoryIncome = 0.10, theoryResearchDiscount = 0.00, theoryTravelDiscount = 0.00, theoryLogistics = 0.00, buttonDutyCycle = 0.08 };
                case 1: return new ProfileFactors { stationMult = 1.05, theoryIncome = 0.15, theoryResearchDiscount = 0.10, theoryTravelDiscount = 0.10, theoryLogistics = 0.10, buttonDutyCycle = 0.08 };
                case 2: return new ProfileFactors { stationMult = 1.30, theoryIncome = 0.25, theoryResearchDiscount = 0.15, theoryTravelDiscount = 0.15, theoryLogistics = 0.25, buttonDutyCycle = 0.08 };
                case 3: return new ProfileFactors { stationMult = 1.55, theoryIncome = 0.30, theoryResearchDiscount = 0.20, theoryTravelDiscount = 0.20, theoryLogistics = 0.35, buttonDutyCycle = 0.07 };
                case 4: return new ProfileFactors { stationMult = 1.80, theoryIncome = 0.35, theoryResearchDiscount = 0.22, theoryTravelDiscount = 0.22, theoryLogistics = 0.50, buttonDutyCycle = 0.07 };
                default: return new ProfileFactors { stationMult = 2.05, theoryIncome = 0.45, theoryResearchDiscount = 0.25, theoryTravelDiscount = 0.25, theoryLogistics = 0.65, buttonDutyCycle = 0.07 };
            }
        }

        // Default: AveragePlayer (uso moderato di Stazione Orbitale, Teorie e Pulsante Energia)
        switch (planetIdx)
        {
            case 0: return new ProfileFactors { stationMult = 1.00, theoryIncome = 0.10, theoryResearchDiscount = 0.00, theoryTravelDiscount = 0.00, theoryLogistics = 0.00, buttonDutyCycle = 0.08 };
            case 1: return new ProfileFactors { stationMult = 1.05, theoryIncome = 0.12, theoryResearchDiscount = 0.08, theoryTravelDiscount = 0.08, theoryLogistics = 0.08, buttonDutyCycle = 0.08 };
            case 2: return new ProfileFactors { stationMult = 1.20, theoryIncome = 0.20, theoryResearchDiscount = 0.12, theoryTravelDiscount = 0.12, theoryLogistics = 0.20, buttonDutyCycle = 0.08 };
            case 3: return new ProfileFactors { stationMult = 1.38, theoryIncome = 0.25, theoryResearchDiscount = 0.15, theoryTravelDiscount = 0.15, theoryLogistics = 0.30, buttonDutyCycle = 0.07 };
            case 4: return new ProfileFactors { stationMult = 1.55, theoryIncome = 0.30, theoryResearchDiscount = 0.18, theoryTravelDiscount = 0.18, theoryLogistics = 0.40, buttonDutyCycle = 0.07 };
            default: return new ProfileFactors { stationMult = 1.75, theoryIncome = 0.38, theoryResearchDiscount = 0.20, theoryTravelDiscount = 0.20, theoryLogistics = 0.50, buttonDutyCycle = 0.07 };
        }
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
        if (number < 1000) return number.ToString("F2");
        return $"{number.Mantissa:F2}e{number.Exponent}";
    }

    private string FormatTime(double totalSeconds)
    {
        int days = (int)(totalSeconds / 86400);
        int hours = (int)((totalSeconds % 86400) / 3600);
        int mins = (int)((totalSeconds % 3600) / 60);
        return $"{days}d {hours}h {mins}m";
    }
}
