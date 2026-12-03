using UnityEngine;
using UnityEditor;
using BreakInfinity;
using System.Collections.Generic;
using System.Text;

public class GameSimulationTool : EditorWindow
{
    private float simulationStepSeconds = 60f;
    private bool autoBuyUpgrades = true;

    // --- DATI REPORT ---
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
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Premi PLAY per usare questo tool!", MessageType.Info);
            return;
        }

        if (GameManager.Instance == null || ResearchManager.Instance == null)
        {
            GUILayout.Label("In attesa del GameManager...");
            return;
        }

        // --- HEADER STATS ---
        GUILayout.Label("STATISTICHE ATTUALI", EditorStyles.boldLabel);
        try
        {
            EditorGUILayout.LabelField("Tempo Simulato:", FormatTime(_totalSimulatedSeconds));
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
                
                EditorGUILayout.LabelField($"Pianeta Attuale:", $"Pianeta {pIndex}");
                EditorGUILayout.LabelField("Valore Pianeta:", $"{FormatNumber(pValue)} / {reqString}");
            }
        }
        catch { }

        // --- SEZIONE TARATURA LIVE PARAMETRI TERMODINAMICA ---
        if (Application.isPlaying && GameManager.Instance != null)
        {
            GUILayout.Space(8);
            _showThermalSettings = EditorGUILayout.Foldout(_showThermalSettings, "TARATURA LIVE TERMODINAMICA & PULSANTE", true, EditorStyles.foldoutHeader);
            if (_showThermalSettings)
            {
                EditorGUI.indentLevel++;
                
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
        }

        GUILayout.Space(10);
        autoBuyUpgrades = EditorGUILayout.Toggle("Auto-Buy Upgrades", autoBuyUpgrades);
        
        // --- CONTROLLI SIMULAZIONE ---
        GUILayout.Space(10);
        GUILayout.Label("SIMULAZIONE", EditorStyles.boldLabel);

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

        // --- GESTIONE REPORT ---
        GUILayout.Label($"REPORT ({_reportLog.Count} righe)", EditorStyles.boldLabel);
        
        if (GUILayout.Button("COPIA CSV (Per Excel)", GUILayout.Height(40)))
        {
            CopyToClipboard();
        }

        if (GUILayout.Button("Reset Dati Simulazione"))
        {
            _totalSimulatedSeconds = 0;
            _reportLog.Clear();
            Debug.Log("Dati simulazione resettati.");
        }

        // Preview del log (ultime 5 righe)
        GUILayout.Label("Anteprima Log (Ultime righe):", EditorStyles.miniLabel);
        
        string preview = "";
        int start = Mathf.Max(0, _reportLog.Count - 5);
        for (int i = start; i < _reportLog.Count; i++) preview += _reportLog[i] + "\n";
        
        EditorGUILayout.HelpBox(preview, MessageType.None);
    }

    private void SimulateTime(float totalSeconds)
    {
        float step = totalSeconds <= 60 ? 1f : simulationStepSeconds; 
        int steps = Mathf.CeilToInt(totalSeconds / step);
        
        int startUpgrades = CountTotalUpgrades();
        
        // Accumulatore locale per la crescita emitter
        double simEmitterAccumulator = 0;

        for (int i = 0; i < steps; i++)
        {
            // 1. Produzione & Logistica
            BigDouble income = GameManager.Instance.EffectiveIncomePerSec * step;
            GameManager.Instance.AddEnergy(income);

            // 2. Crescita Emitter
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

            // 3. Auto-Buy
            if (autoBuyUpgrades) BuyUpgrades();
        }

        // Aggiorna tempo totale
        _totalSimulatedSeconds += totalSeconds;
        GameManager.Instance.ForceUIUpdate();

        // REGISTRAZIONE DATI NEL REPORT
        RecordDataLog(totalSeconds, CountTotalUpgrades() - startUpgrades);
    }

    private int CountTotalUpgrades()
    {
        int total = 0;
        if (ResearchManager.Instance == null) return 0;
        foreach (var r in ResearchManager.Instance.allResearches) total += r.currentLevel;
        return total;
    }

    private int BuyUpgrades()
    {
        int bought = 0;
        if (ResearchManager.Instance == null) return 0;

        foreach (var item in ResearchManager.Instance.allResearches)
        {
            if (item.IsMaxed()) continue;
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

    // --- SISTEMA DI LOGGING CORRETTO E AMPLIATO ---
    private void RecordDataLog(float secondsSkipped, int upgradesBought)
    {
        if (_reportLog.Count == 0)
        {
            // Header del CSV Aggiornato con Planet_Index
            _reportLog.Add("Time_Total_Sec;Time_Formatted;Planet_Index;Energy;Income_Net;Income_Raw;Logistics_Cap;Emitters;Upgrades_Bought_In_Step;Current_Nodes;Potential_Nodes;Planet_Value;Planet_Req");
        }

        var gm = GameManager.Instance;
        
        // Calcolo sicuro del Planet Value e Requirement
        BigDouble planetVal = 0;
        BigDouble planetReq = 0;
        int currentPlanet = 1; // Default se manca il PlanetManager
        
        if (PlanetManager.Instance != null)
        {
            currentPlanet = PlanetManager.Instance.currentPlanetIndex + 1; // Partiamo da 1 invece che da 0 per comodità di lettura
            planetVal = PlanetManager.Instance.CalculatePlanetValue();
            var pData = PlanetManager.Instance.GetCurrentPlanetData();
            if (pData != null) planetReq = pData.GetRequiredPlanetValue();
        }

        // Formattazione della riga (Nota i 13 parametri da {0} a {12})
        string line = string.Format("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};{10};{11};{12}",
            _totalSimulatedSeconds,
            FormatTime(_totalSimulatedSeconds),
            currentPlanet,                                // <--- AGGIUNTO IL PIANETA ATTUALE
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

    // --- FORMATTAZIONE VISUALE ---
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
