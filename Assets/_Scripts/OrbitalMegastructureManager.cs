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

    [Tooltip("Tempo di costruzione in secondi di questo specifico stadio (25s al Livello 1, 180s dal 2 in poi)")]
    public float constructionTimeSeconds = 180f;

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

        switch (fallbackIndex)
        {
            case 0: return 1e11;
            case 1: return 1e14;
            case 2: return 50;
            case 3: return 1e18;
            case 4: return 250;
            case 5: return 1e22;
            case 6: return 1000;
            case 7: return 5000;
            default: return 1e11;
        }
    }

    public string GetEffectiveDescription(int fallbackIndex = 0)
    {
        if (!string.IsNullOrEmpty(stageDescription)) return stageDescription;
        return OrbitalMegastructureManager.GetDefaultStageDescription(fallbackIndex);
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

    private static readonly string[] Tier1Descriptions =
    {
        "Tier 1 (1/8 - 45°): Costruisci il primo settore portante. Inizia l'ancoraggio della megastruttura.",
        "Tier 1 (2/8 - 90°): Estende l'anello orbitale fino a 90° con tralicci di sostegno e giroscopi stabilizzatori.",
        "Tier 1 (3/8 - 135°): Condotti di trasferimento ad alta pressione e tralicci in lega di Iridio.",
        "Tier 1 (4/8 - 180°): Semicerchio orbitale completo a 180°. Raggiunto il primo arco continuo planetario.",
        "Tier 1 (5/8 - 225°): Ancore inerziali di profondità e sovrastruttura per il quinto quadrante.",
        "Tier 1 (6/8 - 270°): Tre quarti di anello orbitale e linee di distribuzione gravitazionale.",
        "Tier 1 (7/8 - 315°): Settore di pre-chiusura orbitale con raccordi pressurizzati ad alta tensione.",
        "Tier 1 (8/8 - 360°): Chiusura finale dell'Anello Orbitale Mk I! Circuito chiuso con raddoppio globale."
    };

    private static readonly string[] Tier1Costs = { "1e11", "1e14", "50", "1e18", "250", "1e22", "1000", "5000" };
    private static readonly StationPieceCurrency[] Tier1Currencies =
    {
        StationPieceCurrency.Energy, StationPieceCurrency.Energy, StationPieceCurrency.PureIridium, StationPieceCurrency.Energy,
        StationPieceCurrency.PureIridium, StationPieceCurrency.Energy, StationPieceCurrency.PureIridium, StationPieceCurrency.PureIridium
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
        double bonusPercent = 15.0 * (1.0 + 0.5 * tier);
        double completionMult = 2.0 + 0.5 * tier;

        string tierAction;
        switch (tier)
        {
            case 1: tierAction = "Installa collettori gravitazionali e la seconda corona orbitale"; break;
            case 2: tierAction = "Integra bobine superconduttrici al plasma ad alta densità"; break;
            case 3: tierAction = "Collega nodi collettori Dyson-ibridi lungo l'orbita equatoriale"; break;
            case 4: tierAction = "Ancora stabilizzatori di singolarità e risonatori quantistici"; break;
            default: tierAction = $"Potenzia la sovrastruttura orbitale di Tier {tier + 1}"; break;
        }

        if (step == StagesPerTier)
        {
            return $"Tier {tier + 1} ({step}/8 - {angle}°): {tierAction}. Completa l'anello Mk {tier + 1} attivando il moltiplicatore di chiusura x{completionMult:0.#}!";
        }

        return $"Tier {tier + 1} ({step}/8 - {angle}°): {tierAction}. (+{bonusPercent:0.#}% resa Tier {tier + 1})";
    }

    public static StationPieceCurrency GetDefaultStageCurrency(int index)
    {
        if (index >= 0 && index < Tier1Currencies.Length)
        {
            return Tier1Currencies[index];
        }

        int step = index % StagesPerTier; // 0..7
        // Nei Tier superiori: gli stadi 3, 6 e 8 (indici 2, 5, 7) richiedono Iridio Puro; gli altri Energia
        return (step == 2 || step == 5 || step == 7)
            ? StationPieceCurrency.PureIridium
            : StationPieceCurrency.Energy;
    }

    public static string GetDefaultStageCostString(int index)
    {
        if (index >= 0 && index < Tier1Costs.Length)
        {
            return Tier1Costs[index];
        }

        int tier = index / StagesPerTier; // 1 = Tier 2, 2 = Tier 3, 3 = Tier 4, 4 = Tier 5, ...
        int step = index % StagesPerTier; // 0..7

        if (GetDefaultStageCurrency(index) == StationPieceCurrency.PureIridium)
        {
            // Progressione Iridio Puro sostenibile tra Tier 2 e Tier 5+
            double[] tierBaseIridium = { 50.0, 1500.0, 8000.0, 22000.0, 50000.0 };
            double baseIri = tier < tierBaseIridium.Length
                ? tierBaseIridium[tier]
                : 50000.0 * System.Math.Pow(2.0, tier - 4);

            double stepFactor = step == 2 ? 1.0 : (step == 5 ? 2.0 : 3.5);
            double finalIri = System.Math.Round((baseIri * stepFactor) / 50.0) * 50.0;
            return ((long)System.Math.Max(50.0, finalIri)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // Progressione Energia tarata da Tier 2 (1e23..1e28) fino a Tier 5 (1e39..1e44+)
        // Base esponente: Tier 2 parte da 1e23 (+5/6 ordini per Tier)
        int[] energyStepOffsets = { 0, 1, 2, 2, 3, 4, 4, 5 };
        int baseExp = 18 + (tier * 5) + energyStepOffsets[step];
        return $"1e{baseExp}";
    }

    public static float GetDefaultConstructionTime(int index)
    {
        return index == 0 ? 25f : 180f;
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
