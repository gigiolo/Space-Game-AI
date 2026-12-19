// --- File: _Scripts\OrbitalMegastructureManager.cs ---
using UnityEngine;
using System.Collections.Generic;
using BreakInfinity;

[System.Serializable]
public class MegastructureStage
{
    [Tooltip("Nome descrittivo o titolo dello stadio (es. Segmento I (45°))")]
    public string stageName;
    
    [TextArea(1, 3)]
    [Tooltip("Descrizione mostrata nel menu per questo stadio")]
    public string stageDescription;

    [Tooltip("Valuta richiesta: Energia o Iridio Puro")]
    public StationPieceCurrency currency = StationPieceCurrency.Energy;

    [Tooltip("Costo per questo specifico stadio (es. '1e11', '1e14', '50', '1000')")]
    public string cost = "";

    [Tooltip("Nome icona (es. 'saturn', 'iridium')")]
    public string iconName = "";

    [Tooltip("Tempo di costruzione in secondi di questo specifico stadio (default 10s)")]
    public float constructionTimeSeconds = 10f;

    [Tooltip("La ricerca che sblocca questo modello (legacy)")]
    public ResearchDefinition requiredResearch;
    
    [Tooltip("Il livello minimo della ricerca richiesto per sbloccare questo pezzo (legacy)")]
    public int requiredLevel = 1;
    
    [Tooltip("Il GameObject (figlio) da attivare quando il requisito è soddisfatto")]
    public GameObject visualModel;

    public BigDouble GetParsedCost(int fallbackIndex = 0)
    {
        if (!string.IsNullOrEmpty(cost))
        {
            if (BigDouble.TryParse(cost, out BigDouble val)) return val;
            if (double.TryParse(cost, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double dVal)) return dVal;
        }

        if (fallbackIndex == 0) return 2500;
        if (OrbitalMegastructureManager.TryGetBalancedRingStageCost(fallbackIndex, out BigDouble balancedCost))
            return balancedCost;
        return 1e11;
    }

    public string GetEffectiveDescription(int fallbackIndex = 0)
    {
        return !string.IsNullOrEmpty(stageDescription)
            ? stageDescription
            : OrbitalMegastructureManager.GetDefaultStageDescription(fallbackIndex);
    }

    public float GetConstructionTime(int fallbackIndex = 0)
    {
        if (constructionTimeSeconds > 0) return constructionTimeSeconds;
        return OrbitalMegastructureManager.GetDefaultConstructionTime(fallbackIndex);
    }
}

[RequireComponent(typeof(OrbitalStructure))]
public class OrbitalMegastructureManager : MonoBehaviour
{
    public const int StagesPerTier = 8;
    public const int DefaultRingTiers = 5;
    public const int DefaultTotalRingStages = StagesPerTier * DefaultRingTiers; // 40 stadi totali (5 Tier da 8)

    private static OrbitalMegastructureManager _instance;
    public static OrbitalMegastructureManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<OrbitalMegastructureManager>(FindObjectsInactive.Include);
            }
            return _instance;
        }
        private set => _instance = value;
    }

    [Header("Progressione Struttura")]
    [Tooltip("Inserisci qui i modelli in ordine di sblocco (dal primo pezzo alla struttura completa, supporta 40+ stadi multi-tier).")]
    public List<MegastructureStage> constructionStages = new List<MegastructureStage>();

    private int _currentActiveStageIndex = -1;
    private int _maxUnlockedStageIndex = -1;

    public int CurrentActiveStageIndex => _currentActiveStageIndex;
    public int MaxUnlockedStageIndex => _maxUnlockedStageIndex;

    private static readonly string[] TierNames =
    {
        "Mk I — Strutturale",
        "Mk II — Doppia Corona",
        "Mk III — Plasma Superconduttore",
        "Mk IV — Rete Dyson-Ibrida",
        "Mk V — Singolarità Quantistica"
    };

    private static readonly string[] BalancedRingCosts =
    {
        // Mk I (Tier 1): Stadio 1 in Energia, poi Iridio Puro
        "2500", "15", "25", "40", "60", "90", "130", "200",
        // Mk II (Tier 2): Iridio Puro (Run 1: P3-P4)
        "250", "320", "400", "500", "620", "760", "950", "1200",
        // Mk III (Tier 3): Iridio Puro (Run 1: P5-P6 -> ~1.0e10 cumulativo)
        "1000", "1250", "1500", "1800", "2100", "2500", "3000", "3850",
        // Mk IV (Tier 4): Iridio Puro (Post-Reset Quantistico)
        "6000", "7500", "9500", "12000", "15000", "19000", "24000", "30000",
        // Mk V (Tier 5): Iridio Puro (100% / Endgame)
        "38000", "48000", "60000", "75000", "95000", "120000", "150000", "200000"
    };

    public static bool TryGetBalancedRingStageCost(int index, out BigDouble parsedCost)
    {
        string costStr = GetDefaultStageCostString(index);
        if (BigDouble.TryParse(costStr, out parsedCost)) return true;
        parsedCost = 1000;
        return false;
    }

    private static readonly string[] Tier1Descriptions =
    {
        "Fascia 1 (1/8 - 45°): Ancora il primo settore portante (+30% Produzione Energia & Logistica).",
        "Fascia 1 (2/8 - 90°): Estende l'anello orbitale a 90° con tralicci e giroscopi (x1.30 Produzione & Logistica).",
        "Fascia 1 (3/8 - 135°): Condotti di trasferimento ad alta pressione in Iridio (x1.30 Produzione & Logistica).",
        "Fascia 1 (4/8 - 180°): Semicerchio orbitale continuo a 180° (x1.30 Produzione & Logistica).",
        "Fascia 1 (5/8 - 225°): Ancore inerziali e raccordi di distribuzione (x1.30 Produzione & Logistica).",
        "Fascia 1 (6/8 - 270°): Tre quarti di orbita coperta (x1.30 Produzione & Logistica).",
        "Fascia 1 (7/8 - 315°): Settore di pre-chiusura pressurizzato (x1.30 Produzione & Logistica).",
        "Fascia 1 (8/8 - 360°): Chiusura dell'Anello Orbitale Mk I! Bonus chiusura x5 su Produzione Energia & Logistica (+1 Slot Teoria Fisica)."
    };

    public static string GetDefaultStageTitle(int index)
    {
        int tier = index / StagesPerTier;
        int step = (index % StagesPerTier) + 1;
        int angle = step * 45;
        if (tier == 0)
        {
            string[] roman = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII" };
            return $"Segmento {roman[step - 1]} ({angle}°)";
        }

        string tierLabel = tier < TierNames.Length ? TierNames[tier] : $"Mk {tier + 1} — Sovrastruttura";
        return $"{tierLabel} • Settore {step}/8 ({angle}°)";
    }

    public static string GetDefaultStageDescription(int index)
    {
        if (index >= 0 && index < Tier1Descriptions.Length)
        {
            return Tier1Descriptions[index];
        }

        int tier = index / StagesPerTier;
        int step = (index % StagesPerTier) + 1;
        int angle = step * 45;
        double segMult = StationBonuses.GetRingTierSegmentMultiplier(tier);
        double completionMult = StationBonuses.GetRingTierClosureMultiplier(tier);
        string stepBonusLabel = tier == 0 ? "+30%" : $"x{segMult:0.#}";

        string tierAction;
        switch (tier)
        {
            case 1: tierAction = "Installa collettori gravitazionali e la seconda corona orbitale"; break;
            case 2: tierAction = "Integra bobine superconduttrici al plasma ad alta densità"; break;
            case 3: tierAction = "Collega nodi collettori Dyson-ibridi lungo l'orbita equatoriale"; break;
            case 4: tierAction = "Ancora stabilizzatori di singolarità e risonatori quantistici"; break;
            default: tierAction = $"Potenzia la sovrastruttura orbitale di Fascia {tier + 1}"; break;
        }

        if (step == StagesPerTier)
        {
            string slotUnlockSuffix = tier == 1 ? " (+1 Slot Teoria Fisica)" : "";
            return $"Fascia {tier + 1} ({step}/8 - {angle}°): {tierAction}. Completa Mk {tier + 1} ({stepBonusLabel} + chiusura x{completionMult:0.#} su Produzione & Logistica){slotUnlockSuffix}!";
        }

        return $"Fascia {tier + 1} ({step}/8 - {angle}°): {tierAction}. ({stepBonusLabel} Produzione & Logistica)";
    }

    public static StationPieceCurrency GetDefaultStageCurrency(int index)
    {
        // Regola valute Fase B: Stadio 1 in Energia; stadi 2..40+ tutti in Iridio Puro.
        return index <= 0
            ? StationPieceCurrency.Energy
            : StationPieceCurrency.PureIridium;
    }

    public static string GetDefaultStageCostString(int index)
    {
        if (index >= 0 && index < BalancedRingCosts.Length)
        {
            return BalancedRingCosts[index];
        }

        int extraStage = index - BalancedRingCosts.Length + 1;
        double scaled = 200000.0 * System.Math.Pow(1.28, extraStage);
        double rounded = System.Math.Round(scaled / 1000.0) * 1000.0;
        return ((long)System.Math.Max(200000.0, rounded)).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    public static float GetDefaultConstructionTime(int index)
    {
        return 10f;
    }

    public static RingStageConfig CreateDefaultRingStageConfig(int index)
    {
        var curr = GetDefaultStageCurrency(index);
        string costStr = GetDefaultStageCostString(index);
        BigDouble parsedCost = BigDouble.TryParse(costStr, out BigDouble val) ? val : 1e23;
        string icon = curr == StationPieceCurrency.PureIridium ? "iridium" : "saturn";

        return new RingStageConfig(
            GetDefaultStageTitle(index),
            GetDefaultStageDescription(index),
            curr,
            parsedCost,
            icon,
            GetDefaultConstructionTime(index)
        );
    }

    private void Awake()
    {
        if (_instance == null) _instance = this;
    }

    private void Start()
    {
        // Se c'è già un modello attivo o ereditato dal save, preservalo
        if (_currentActiveStageIndex >= 0)
        {
            EnsureActiveModelVisible();
        }
        else if (_maxUnlockedStageIndex >= 0)
        {
            UpdateVisuals(_maxUnlockedStageIndex);
        }
        else
        {
            DisableAllModels();
        }

        // Sincronizza con OrbitalStationManager se già attivo
        if (OrbitalStationManager.Instance != null)
        {
            int savedStage = OrbitalStationManager.Instance.GetHighestBuiltRingStageIndex();
            if (savedStage >= 0 && savedStage != _currentActiveStageIndex)
            {
                UpdateVisuals(savedStage);
            }
        }
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    [ContextMenu("Compila Dati Economici Default sugli Stadi")]
    public void PopulateDefaultStageEconomics()
    {
        for (int i = 0; i < constructionStages.Count; i++)
        {
            var s = constructionStages[i];
            if (s == null) continue;
            if (string.IsNullOrEmpty(s.stageName) || s.stageName == $"{i + 1}") s.stageName = GetDefaultStageTitle(i);
            if (string.IsNullOrEmpty(s.stageDescription)) s.stageDescription = s.GetEffectiveDescription(i);
            s.currency = GetDefaultStageCurrency(i);
            if (string.IsNullOrEmpty(s.cost)) s.cost = GetDefaultStageCostString(i);
            if (string.IsNullOrEmpty(s.iconName)) s.iconName = s.currency == StationPieceCurrency.PureIridium ? "iridium" : "saturn";
            if (s.constructionTimeSeconds <= 0f) s.constructionTimeSeconds = GetDefaultConstructionTime(i);
        }
    }

    [ContextMenu("Espandi a 40 Stadi (5 Tier) e Compila Dati")]
    public void ExpandToDefault40Stages()
    {
        if (constructionStages == null) constructionStages = new List<MegastructureStage>();

        while (constructionStages.Count < DefaultTotalRingStages)
        {
            constructionStages.Add(new MegastructureStage());
        }

        for (int i = 0; i < constructionStages.Count; i++)
        {
            var s = constructionStages[i];
            if (s == null)
            {
                s = new MegastructureStage();
                constructionStages[i] = s;
            }

            // Per gli stadi oltre i primi 8 o ancora vuoti, compila i valori bilanciati multi-tier
            if (i >= 8 || string.IsNullOrEmpty(s.stageName) || s.stageName == $"{i + 1}")
            {
                s.stageName = GetDefaultStageTitle(i);
            }
            if (string.IsNullOrEmpty(s.stageDescription))
            {
                s.stageDescription = GetDefaultStageDescription(i);
            }
            s.currency = GetDefaultStageCurrency(i);
            if (i >= 8 || string.IsNullOrEmpty(s.cost))
            {
                s.cost = GetDefaultStageCostString(i);
            }
            if (string.IsNullOrEmpty(s.iconName))
            {
                s.iconName = s.currency == StationPieceCurrency.PureIridium ? "iridium" : "saturn";
            }
            if (s.constructionTimeSeconds <= 0f)
            {
                s.constructionTimeSeconds = GetDefaultConstructionTime(i);
            }
        }
    }

    /// <summary>
    /// Restituisce il modello 3D più adatto per lo stadio richiesto.
    /// Se lo stadio (es. 9..40) non ha ancora un visualModel dedicato in Inspector,
    /// effettua il fallback sull'ultimo modello valido precedente (es. Level_8 a 360°) invece di nascondere l'anello.
    /// </summary>
    public GameObject GetVisualModelForStage(int stageIndex)
    {
        if (stageIndex < 0 || constructionStages == null || constructionStages.Count == 0) return null;

        int clamped = Mathf.Min(stageIndex, constructionStages.Count - 1);
        for (int i = clamped; i >= 0; i--)
        {
            if (constructionStages[i] != null && constructionStages[i].visualModel != null)
            {
                return constructionStages[i].visualModel;
            }
        }
        return null;
    }

    /// <summary>
    /// Imposta direttamente lo stadio visivo della megastruttura acquistato attivamente dal giocatore.
    /// </summary>
    public void SetStage(int stageIndex)
    {
        if (stageIndex >= 0)
        {
            UpdateVisuals(stageIndex);
        }
        else
        {
            _currentActiveStageIndex = -1;
            _maxUnlockedStageIndex = -1;
            DisableAllModels();
        }
    }

    /// <summary>
    /// Sblocca e attiva lo stadio acquistato.
    /// </summary>
    public void UnlockStageByPurchase(int stageIndex)
    {
        SetStage(stageIndex);
    }

    /// <summary>
    /// Metodo mantenuto per retrocompatibilità. Il controllo automatico tramite ricerche
    /// è stato sostituito dall'acquisto attivo tramite scheda Cantiere Orbitale / Stazione.
    /// </summary>
    [System.Obsolete("Sostituito dall'acquisto attivo del giocatore tramite OrbitalStationManager.")]
    public void CheckConstructionProgress()
    {
        // Se siamo in transito o abbiamo già uno stadio attivo, assicuriamo la visibilità
        EnsureActiveModelVisible();
    }

    public void EnsureActiveModelVisible()
    {
        if (_currentActiveStageIndex >= 0)
        {
            GameObject model = GetVisualModelForStage(_currentActiveStageIndex);
            if (model != null && !model.activeSelf)
            {
                model.SetActive(true);
            }
            return;
        }

        int targetIndex = _maxUnlockedStageIndex >= 0 ? _maxUnlockedStageIndex : (constructionStages.Count > 0 ? constructionStages.Count - 1 : -1);
        if (targetIndex >= 0)
        {
            _maxUnlockedStageIndex = targetIndex;
            UpdateVisuals(targetIndex);
        }
    }

    public void UpdateVisuals(int newStageIndex)
    {
        if (newStageIndex < 0) return; // Protezione: non disabilitare mai i modelli se l'indice è invalido

        _currentActiveStageIndex = newStageIndex;
        if (newStageIndex > _maxUnlockedStageIndex)
        {
            _maxUnlockedStageIndex = newStageIndex;
        }

        DisableAllModels();

        GameObject modelToActivate = GetVisualModelForStage(_currentActiveStageIndex);
        if (modelToActivate != null)
        {
            modelToActivate.SetActive(true);
        }
    }

    public void SaveStage(SaveData data)
    {
        if (data != null)
        {
            data.orbitalStationVisualStage = Mathf.Max(_currentActiveStageIndex, _maxUnlockedStageIndex);
        }
    }

    public void LoadStage(SaveData data)
    {
        if (data != null && data.orbitalStationVisualStage >= 0)
        {
            _maxUnlockedStageIndex = data.orbitalStationVisualStage;
            UpdateVisuals(data.orbitalStationVisualStage);
        }
    }

    private void DisableAllModels()
    {
        foreach (var stage in constructionStages)
        {
            if (stage.visualModel != null)
            {
                stage.visualModel.SetActive(false);
            }
        }
    }
}
