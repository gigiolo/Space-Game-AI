// --- File: _Scripts\OrbitalEnginesManager.cs ---
using System.Collections.Generic;
using UnityEngine;
using BreakInfinity;

[System.Serializable]
public class EngineStage
{
    [Tooltip("Nome descrittivo o titolo del livello (es. Motori Stazione - Livello 1)")]
    public string stageName = "Motori Stazione";

    [TextArea(1, 3)]
    [Tooltip("Descrizione mostrata nel menu a questo livello")]
    public string stageDescription = "";

    [Tooltip("Valuta richiesta: Energia o Iridio Puro (selezionabile da tendina)")]
    public StationPieceCurrency currency = StationPieceCurrency.Energy;

    [Tooltip("Costo per questo livello (es. '1e11', '75', '1e15')")]
    public string cost = "1e11";

    [Tooltip("Nome icona (es. 'Engine_Icons/engine_ring_t1', 'iridium')")]
    public string iconName = "Engine_Icons/engine_ring_t1";

    [Tooltip("Tempo di costruzione del cantiere in secondi")]
    public float constructionTimeSeconds = 30f;

    [Tooltip("Il GameObject 3D (figlio) da attivare per questo livello (assegnabile in seguito quando modellato)")]
    public GameObject visualModel;

    public float GetConstructionTime(int fallbackIndex = 0)
    {
        if (constructionTimeSeconds > 0) return constructionTimeSeconds;
        float[] defaultTimes = { 30f, 90f, 240f };
        if (fallbackIndex >= 0 && fallbackIndex < defaultTimes.Length)
            return defaultTimes[fallbackIndex];
        return 30f;
    }

    public BigDouble GetParsedCost(int fallbackIndex = 0)
    {
        if (!string.IsNullOrEmpty(cost))
        {
            if (BigDouble.TryParse(cost, out BigDouble val)) return val;
            if (double.TryParse(cost, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double dVal)) return dVal;
        }

        switch (fallbackIndex)
        {
            case 0: return 1e11; // 100B
            case 1: return 75;   // 75 Iridio
            case 2: return 1e15; // 1Q
            default: return 1e11;
        }
    }

    public string GetEffectiveDescription(int fallbackIndex = 0)
    {
        if (!string.IsNullOrEmpty(stageDescription)) return stageDescription;

        switch (fallbackIndex)
        {
            case 0: return "Livello 1/3: Installa i propulsori a ioni di assetto e orientamento orbitale della stazione.";
            case 1: return "Livello 2/3: Propulsori vettoriali al plasma per correzioni dinamiche e stabilizzazione gravitazionale.";
            case 2: return "Livello 3/3: Reattori a fusione termonucleare e curvatura sub-luce. Sistema motori completato.";
            default: return "Potenziamento motori della stazione spaziale.";
        }
    }
}

/// <summary>
/// Gestore dedicato ai Motori della Stazione Spaziale (situato sotto AAA_Orbital_Structures o associabile nella scena).
/// Gestisce i 3 livelli (Level_1, Level_2, Level_3) e i relativi costi e valute
/// (Energia o Iridio Puro) configurabili direttamente dall'Inspector di Unity.
/// I modelli 3D possono essere assegnati direttamente nell'Inspector o lasciati null in attesa di modellazione.
/// </summary>
public class OrbitalEnginesManager : MonoBehaviour
{
    public static OrbitalEnginesManager Instance
    {
        get
        {
            if (_isApplicationQuitting) return null;
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<OrbitalEnginesManager>();
                if (_instance == null)
                {
                    GameObject enginesGO = GameObject.Find("Engines");
                    if (enginesGO == null)
                    {
                        GameObject root = GameObject.Find("AAA_Orbital_Structures");
                        if (root != null)
                        {
                            Transform enginesT = root.transform.Find("Engines");
                            if (enginesT == null) enginesT = root.transform.Find("Motori");
                            if (enginesT != null) enginesGO = enginesT.gameObject;
                        }
                    }

                    if (enginesGO == null)
                    {
                        enginesGO = new GameObject("OrbitalEnginesManager");
                    }

                    _instance = enginesGO.GetComponent<OrbitalEnginesManager>();
                    if (_instance == null)
                    {
                        _instance = enginesGO.AddComponent<OrbitalEnginesManager>();
                    }
                }
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static OrbitalEnginesManager _instance;
    private static bool _isApplicationQuitting = false;

    [Header("Progressione Motori Stazione")]
    [Tooltip("Configura qui i 3 livelli dei Motori (prezzo, valuta Energia/Iridio e modello 3D opzionale).")]
    public List<EngineStage> engineStages = new List<EngineStage>();

    private int _currentActiveLevel = 0; // 0 = non costruito, 1..3 = livelli attivi

    public int CurrentActiveLevel => _currentActiveLevel;
    public bool HasActiveEngines => _currentActiveLevel > 0;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(this);
            return;
        }
        _instance = this;
        _isApplicationQuitting = false;

        EnsureStagesConfigured();
    }

    private void OnApplicationQuit()
    {
        _isApplicationQuitting = true;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void Start()
    {
        // Motori della stazione rimossi dal design con il passaggio al Wormhole diretto.
        _currentActiveLevel = 0;
        DisableAllModels();
    }

    /// <summary>
    /// Attiva il modello 3D corrispondente al livello raggiunto (1 = Level_1, 2 = Level_2, 3 = Level_3) se assegnato.
    /// Se level == 0, tutti i modelli sono disattivati.
    /// </summary>
    public void UpdateVisuals(int level)
    {
        _currentActiveLevel = level;
        DisableAllModels();

        if (level >= 1 && level <= engineStages.Count)
        {
            var stage = engineStages[level - 1];
            if (stage != null && stage.visualModel != null)
            {
                stage.visualModel.SetActive(true);
            }
        }
    }

    public void DisableAllModels()
    {
        for (int i = 0; i < engineStages.Count; i++)
        {
            if (engineStages[i] != null && engineStages[i].visualModel != null)
            {
                engineStages[i].visualModel.SetActive(false);
            }
        }
    }

    private void EnsureStagesConfigured()
    {
        if (engineStages.Count == 0)
        {
            PopulateDefaultEnginesEconomics();
        }
        else
        {
            AutoAssignChildModelsIfMissing();
        }
    }

    [ContextMenu("Compila Dati Predefiniti Motori (3 Livelli)")]
    public void PopulateDefaultEnginesEconomics()
    {
        string[] defaultNames = { "Motori Stazione - Livello 1", "Motori Stazione - Livello 2", "Motori Stazione - Livello 3" };
        string[] defaultCosts = { "1e11", "75", "1e15" };
        StationPieceCurrency[] defaultCurrencies = { StationPieceCurrency.Energy, StationPieceCurrency.PureIridium, StationPieceCurrency.Energy };
        string[] defaultIcons = { "Engine_Icons/engine_ring_t1", "Engine_Icons/engine_ring_t2", "Engine_Icons/engine_ring_t3" };
        float[] defaultTimes = { 30f, 90f, 240f };

        if (engineStages.Count < 3)
        {
            while (engineStages.Count < 3) engineStages.Add(new EngineStage());
        }

        for (int i = 0; i < 3; i++)
        {
            var s = engineStages[i];
            if (string.IsNullOrEmpty(s.stageName)) s.stageName = defaultNames[i];
            if (string.IsNullOrEmpty(s.stageDescription)) s.stageDescription = s.GetEffectiveDescription(i);
            s.currency = defaultCurrencies[i];
            if (string.IsNullOrEmpty(s.cost)) s.cost = defaultCosts[i];
            if (string.IsNullOrEmpty(s.iconName)) s.iconName = defaultIcons[i];
            if (s.constructionTimeSeconds <= 0f) s.constructionTimeSeconds = defaultTimes[i];
        }

        AutoAssignChildModelsIfMissing();
    }

    private void AutoAssignChildModelsIfMissing()
    {
        // Se in futuro vengono aggiunti figli "Level_1", "Level_2", "Level_3" sotto Engines o nell'oggetto corrente
        for (int i = 0; i < engineStages.Count && i < 3; i++)
        {
            if (engineStages[i].visualModel == null)
            {
                string childName = $"Level_{i + 1}";
                Transform child = transform.Find(childName);
                if (child == null)
                {
                    Transform enginesChild = transform.Find("Engines");
                    if (enginesChild == null) enginesChild = transform.Find("Motori");
                    if (enginesChild != null) child = enginesChild.Find(childName);
                }
                if (child != null)
                {
                    engineStages[i].visualModel = child.gameObject;
                }
            }
        }
    }
}
