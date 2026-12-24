// --- File: _Scripts\StationModuleConfig.cs ---
using UnityEngine;
using BreakInfinity;

public enum StationModuleType
{
    LogisticsBay,         // id: "mod_logistics"
    CommunicationTower,   // id: "mod_comm"
    OrbitalLab,           // id: "mod_lab"
    IridiumVault,         // id: "mod_vault"
    ThermalRadiators,     // id: "mod_solar"
    SuperCondenser,       // id: "mod_condenser"
    TheoryAstrolabe,      // id: "mod_astrolabe"
    Custom                // id personalizzato
}

/// <summary>
/// Componente da attaccare a ciascun GameObject di una struttura/modulo della stazione spaziale.
/// Consente di regolare comodamente dall'Inspector di Unity:
/// - Prezzo base del livello 1
/// - Valuta (Energia o Iridio)
/// - Moltiplicatore di prezzo per i livelli successivi
/// - Livello massimo
/// - Testi e icona mostrati nel menu
/// - Modello 3D nello spazio da attivare quando il modulo viene costruito/potenziato.
/// </summary>
[DisallowMultipleComponent]
public class StationModuleConfig : MonoBehaviour
{
    [Header("Identificazione Modulo")]
    [Tooltip("Seleziona il modulo corrispondente per collegare automaticamente i bonus e la logica di gioco")]
    public StationModuleType moduleType = StationModuleType.LogisticsBay;

    [Tooltip("ID personalizzato (utilizzato solo se moduleType è impostato su 'Custom')")]
    public string customId = "";

    [Header("Testi Mostrati nel Menu")]
    public string moduleTitle = "Nuovo Modulo";
    [TextArea(2, 4)]
    public string description = "Descrizione del modulo e dei suoi bonus.";
    public string iconName = "satellite";

    [Header("Economia e Prezzi (Modificabili da Inspector)")]
    public StationPieceCurrency currency = StationPieceCurrency.Energy;

    [Tooltip("Costo base per acquistare il Livello 1 (es. '5e10', '25', '1e12', '75', '2e11')")]
    public string baseCost = "5e10";

    [Tooltip("Moltiplicatore di prezzo per ogni livello successivo (es. 2.5, 4.0, 8.0)")]
    public float costMultiplier = 4.0f;

    [Tooltip("Livello massimo acquistabile dal giocatore")]
    public int maxLevel = 5;

    [Header("Tempi di Costruzione (Modificabili da Inspector)")]
    [Tooltip("Tempo di costruzione del Livello 1 introduttivo in secondi (es. 25s)")]
    public float baseConstructionTime = 25f;

    [Tooltip("Moltiplicatore del tempo per i livelli successivi (<= 1.0 usa il tempo fisso standard da 180s)")]
    public float timeMultiplier = 1.0f;

    [Header("Visual 3D nello Spazio (Opzionale)")]
    [Tooltip("GameObject 3D da attivare quando il modulo è costruito (livello > 0)")]
    public GameObject visualModel;

    [Tooltip("Modelli 3D specifici per ogni livello (opzionale se hai modelli diversi per ciascun upgrade)")]
    public GameObject[] visualModelsByLevel;

    public string GetModuleId()
    {
        switch (moduleType)
        {
            case StationModuleType.LogisticsBay: return "mod_logistics";
            case StationModuleType.CommunicationTower: return "mod_comm";
            case StationModuleType.OrbitalLab: return "mod_lab";
            case StationModuleType.IridiumVault: return "mod_vault";
            case StationModuleType.ThermalRadiators: return "mod_solar";
            case StationModuleType.SuperCondenser: return "mod_condenser";
            case StationModuleType.TheoryAstrolabe: return "mod_astrolabe";
            default: return !string.IsNullOrEmpty(customId) ? customId : "mod_custom";
        }
    }

    public BigDouble GetParsedBaseCost()
    {
        if (!string.IsNullOrEmpty(baseCost))
        {
            if (BigDouble.TryParse(baseCost, out BigDouble val)) return val;
            if (double.TryParse(baseCost, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double dVal)) return dVal;
        }
        return 1e10;
    }

    public float GetConstructionTime(int targetLevel)
    {
        if (targetLevel <= 1) return baseConstructionTime;
        if (timeMultiplier <= 1f) return 180f;
        int lvlIndex = Mathf.Max(0, targetLevel - 1);
        return baseConstructionTime * Mathf.Pow(timeMultiplier, lvlIndex);
    }

    public void UpdateVisuals(int level)
    {
        if (visualModelsByLevel != null && visualModelsByLevel.Length > 0)
        {
            for (int i = 0; i < visualModelsByLevel.Length; i++)
            {
                if (visualModelsByLevel[i] != null)
                {
                    visualModelsByLevel[i].SetActive(i == level - 1);
                }
            }
        }
        else if (visualModel != null)
        {
            visualModel.SetActive(level > 0);
        }
    }

    private void Reset()
    {
        ApplyDefaultsForType();
    }

    [ContextMenu("Carica Testi e Costi Predefiniti")]
    public void ApplyDefaultsForType()
    {
        switch (moduleType)
        {
            case StationModuleType.LogisticsBay:
                moduleTitle = "Baia Logistica & Docks Sonde";
                description = "Hangar di lancio e attracco orbitale delle sonde. Riduce il tempo di volo di tutte le missioni del 5% per livello.";
                currency = StationPieceCurrency.Energy;
                baseCost = "5e10";
                costMultiplier = 4.0f;
                maxLevel = 5;
                baseConstructionTime = 25f;
                timeMultiplier = 1.0f;
                iconName = "spaceship";
                break;
            case StationModuleType.CommunicationTower:
                moduleTitle = "Torre Telecomunicazioni Orbitale";
                description = "Antenne e parabole satellitari a lungo raggio. Aumenta gli slot disponibili per lanciare sonde in simultanea (+1 slot per livello).";
                currency = StationPieceCurrency.PureIridium;
                baseCost = "25";
                costMultiplier = 2.5f;
                maxLevel = 5;
                baseConstructionTime = 25f;
                timeMultiplier = 1.0f;
                iconName = "radio";
                break;
            case StationModuleType.OrbitalLab:
                moduleTitle = "Laboratorio Scientifico Orbitale";
                description = "Centrifuga di ricerca avanzata a gravità zero. Moltiplica stabilmente la produzione globale di energia a terra (+25% per livello).";
                currency = StationPieceCurrency.Energy;
                baseCost = "1e12";
                costMultiplier = 8.0f;
                maxLevel = 5;
                baseConstructionTime = 25f;
                timeMultiplier = 1.0f;
                iconName = "quantum-computing";
                break;
            case StationModuleType.IridiumVault:
                moduleTitle = "Magazzino Iridio Orbitale";
                description = "Serbatoi di stoccaggio minerario pressurizzato in orbita. Aumenta la resa dell'Iridio Puro (+25% per livello).";
                currency = StationPieceCurrency.Energy;
                baseCost = "250";
                costMultiplier = 3.0f;
                maxLevel = 5;
                baseConstructionTime = 10f;
                timeMultiplier = 1.0f;
                iconName = "iridium";
                break;
            case StationModuleType.ThermalRadiators:
                moduleTitle = "Array Radiatori Termici Orbitale";
                description = "Grandi pannelli di dissipazione termica nello spazio. Riducono la temperatura planetaria e stabilizzano la rete nanotecnologica (+15% dissipazione per livello).";
                currency = StationPieceCurrency.Energy;
                baseCost = "2e11";
                costMultiplier = 5.0f;
                maxLevel = 5;
                baseConstructionTime = 10f;
                timeMultiplier = 1.0f;
                iconName = "satellite";
                break;
            case StationModuleType.SuperCondenser:
                moduleTitle = "Super Condensatore Orbitante";
                description = "Collettore energetico orbitale che aumenta la capacità di accumulo offline (+25% per livello) e il raffreddamento passivo (+0.0005/s per livello).";
                currency = StationPieceCurrency.Energy;
                baseCost = "1000";
                costMultiplier = 3.0f;
                maxLevel = 5;
                baseConstructionTime = 10f;
                timeMultiplier = 1.0f;
                iconName = "flash";
                break;
            case StationModuleType.TheoryAstrolabe:
                moduleTitle = "Sfera Dati Fisici";
                description = "Sfera Astrolabio 3D per l'elaborazione delle Teorie Fisiche (+1 slot attivo per livello, fino a 5 slot).";
                currency = StationPieceCurrency.Energy;
                baseCost = "750";
                costMultiplier = 2.8f;
                maxLevel = 5;
                baseConstructionTime = 10f;
                timeMultiplier = 1.0f;
                iconName = "atomic";
                break;
        }
    }
}
