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

    [Header("Anello Orbitale Procedurale (Opzionale, priorità sui vecchi Level_1..Level_8)")]
    [Tooltip("Se assegnato (o presente come figlio), pilota la versione procedurale incrementale a 40 stadi con cantieri mobili.")]
    [SerializeField] private OrbitalRingController proceduralRingController;

    public OrbitalRingController ProceduralRingController
    {
        get
        {
            if (proceduralRingController == null)
            {
                proceduralRingController = GetComponentInChildren<OrbitalRingController>(true);
            }
            return proceduralRingController;
        }
    }

    public bool IsProceduralAdditiveMode => ProceduralRingController != null && ProceduralRingController.StageObjectCount > 0;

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
        // Mk I (Tier 1, P1-P2): Stadio 1 in Energia, poi Iridio Puro (370 Iri)
        "2500", "10", "15", "25", "40", "60", "90", "130",
        // Mk II (Tier 2, P3): Iridio Puro (4.200 Iri, cum 4.570)
        "180", "230", "300", "390", "500", "650", "850", "1100",
        // Mk III (Tier 3, P4): Iridio Puro (18.600 Iri, cum 23.170)
        "1250", "1450", "1700", "2000", "2350", "2750", "3250", "3850",
        // Mk IV (Tier 4, P5): Iridio Puro (70.700 Iri, cum 93.870)
        "4500", "5300", "6300", "7500", "8900", "10600", "12600", "15000",
        // Mk V (Tier 5, P6 Endgame): Iridio Puro (381.000 Iri, cum 474.870)
        "20000", "25000", "31000", "38000", "47000", "58000", "72000", "90000"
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
        "Fascia 1 (1/8 - 45°): Ancora il primo settore portante (+15% Produzione Energia & Logistica).",
        "Fascia 1 (2/8 - 90°): Estende l'anello orbitale a 90° con tralicci e giroscopi (x1.15 Produzione & Logistica).",
        "Fascia 1 (3/8 - 135°): Condotti di trasferimento ad alta pressione in Iridio (x1.15 Produzione & Logistica).",
        "Fascia 1 (4/8 - 180°): Semicerchio orbitale continuo a 180° (x1.15 Produzione & Logistica).",
        "Fascia 1 (5/8 - 225°): Ancore inerziali e raccordi di distribuzione (x1.15 Produzione & Logistica).",
        "Fascia 1 (6/8 - 270°): Tre quarti di orbita coperta (x1.15 Produzione & Logistica).",
        "Fascia 1 (7/8 - 315°): Settore di pre-chiusura pressurizzato (x1.15 Produzione & Logistica).",
        "Fascia 1 (8/8 - 360°): Chiusura dell'Anello Orbitale Mk I! Bonus chiusura x3 su Produzione Energia & Logistica."
    };

    public static string GetDefaultStageTitle(int index)
    {
        if (index >= 0 && index < 18)
        {
            int step = index + 1;
            return $"Anello I • Segmento {step}/18 ({step * 20}°)";
        }
        if (index >= 18 && index < 24)
        {
            int step = (index - 18) + 1;
            return $"Anello II • Scafo {step}/6 ({step * 60}°)";
        }
        if (index >= 24 && index < 30)
        {
            int step = (index - 24) + 1;
            return $"Anello II • Bobine Plasma {step}/6 ({step * 60}°)";
        }
        if (index >= 30 && index < 36)
        {
            int step = (index - 30) + 1;
            return $"Anello II • Vele Quantistiche {step}/6 ({step * 60}°)";
        }
        if (index >= 36 && index < 40)
        {
            int step = (index - 36) + 1;
            return $"Anello III • Campo Energetico {step}/4 ({step * 90}°)";
        }

        int extra = index - 39;
        return $"Sovrastruttura Quantistica • Livello +{extra}";
    }

    public static string GetDefaultStageDescription(int index)
    {
        if (index >= 0 && index < 18)
        {
            int step = index + 1;
            int angle = step * 20;
            if (step == 1)
                return "Anello I (1/18 - 20°): Ancora il primo segmento portante alle Ore 2 (+15% Produzione Energia & Logistica).";
            if (step == 18)
                return "Anello I (18/18 - 360°): Chiusura dell'Anello Orbitale interno alle Ore 8! Struttura primaria completa.";
            return $"Anello I ({step}/18 - {angle}°): Estende a tenaglia l'anello orbitale interno con pannellatura e luci di raccordo.";
        }
        if (index >= 18 && index < 24)
        {
            int step = (index - 18) + 1;
            int angle = step * 60;
            if (step == 6)
                return "Anello II Scafo (6/6 - 360°): Chiude il secondo anello orbitale indipendente esterno alle sfere!";
            return $"Anello II Scafo ({step}/6 - {angle}°): Costruisce il secondo anello orbitale indipendente in lenta contro-rotazione.";
        }
        if (index >= 24 && index < 30)
        {
            int step = (index - 24) + 1;
            int angle = step * 60;
            if (step == 6)
                return "Anello II Bobine (6/6 - 360°): Rete di contenimento e canali plasma HDR attivi sull'intero perimetro esterno!";
            return $"Anello II Bobine ({step}/6 - {angle}°): Installa collari di contenimento e binari plasma ad alta energia.";
        }
        if (index >= 30 && index < 36)
        {
            int step = (index - 30) + 1;
            int angle = step * 60;
            if (step == 6)
                return "Anello II Vele (6/6 - 360°): Radiatori verticali e accenti quantistici viola completati sull'intero anello!";
            return $"Anello II Vele ({step}/6 - {angle}°): Monta alette verticali e nodi radianti con accenti viola.";
        }
        if (index >= 36 && index < 40)
        {
            int step = (index - 36) + 1;
            int angle = step * 90;
            if (step == 4)
                return "Anello III Campo (4/4 - 360°): Chiude il campo energetico esterno ciano-viola! Megastruttura Orbitale completata al 100%.";
            return $"Anello III Campo ({step}/4 - {angle}°): Proietta un arco di campo energetico semi-trasparente attorno all'Anello II.";
        }

        return $"Potenzia la sovrastruttura orbitale (Livello {index + 1}).";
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
        double scaled = 90000.0 * System.Math.Pow(1.22, extraStage);
        double rounded = System.Math.Round(scaled / 1000.0) * 1000.0;
        return ((long)System.Math.Max(90000.0, rounded)).ToString(System.Globalization.CultureInfo.InvariantCulture);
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
    /// In modalità procedurale restituisce il singolo pezzo delta (0..39 = stadi 1..40).
    /// Se non è presente il controller procedurale, usa i vecchi modelli Level_1..Level_8.
    /// </summary>
    public GameObject GetVisualModelForStage(int stageIndex)
    {
        if (stageIndex < 0) return null;

        if (IsProceduralAdditiveMode)
        {
            GameObject delta = ProceduralRingController.GetStageObject(stageIndex);
            if (delta != null) return delta;
        }

        if (constructionStages == null || constructionStages.Count == 0) return null;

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
            if (IsProceduralAdditiveMode)
            {
                DisableLegacyModelsOnly();
                ProceduralRingController.ApplyStage(_currentActiveStageIndex + 1);
                return;
            }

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

        if (IsProceduralAdditiveMode)
        {
            DisableLegacyModelsOnly();
            ProceduralRingController.ApplyStage(_currentActiveStageIndex + 1);
            return;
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

    private void DisableLegacyModelsOnly()
    {
        if (constructionStages == null) return;
        for (int i = 0; i < constructionStages.Count; i++)
        {
            if (constructionStages[i] != null && constructionStages[i].visualModel != null)
            {
                constructionStages[i].visualModel.SetActive(false);
            }
        }
    }

    private void DisableAllModels()
    {
        DisableLegacyModelsOnly();
        if (IsProceduralAdditiveMode)
        {
            ProceduralRingController.ApplyStage(0);
        }
    }
}
