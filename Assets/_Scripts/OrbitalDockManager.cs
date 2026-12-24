// --- File: _Scripts\OrbitalDockManager.cs ---
using System.Collections.Generic;
using UnityEngine;
using BreakInfinity;

[System.Serializable]
public class DockStage
{
    [Tooltip("Nome descrittivo o titolo del livello (es. Dock Sonde - Livello 1)")]
    public string stageName = "Dock Sonde";

    [TextArea(1, 3)]
    [Tooltip("Descrizione mostrata nel menu a questo livello")]
    public string stageDescription = "";

    [Tooltip("Valuta richiesta: Energia o Iridio Puro (selezionabile da tendina)")]
    public StationPieceCurrency currency = StationPieceCurrency.Energy;

    [Tooltip("Costo per questo livello (es. '500', '75', '350')")]
    public string cost = "500";

    [Tooltip("Nome icona (es. 'probe_dock', 'spaceship', 'iridium')")]
    public string iconName = "probe_dock";

    [Tooltip("Tempo di costruzione del cantiere in secondi (<= 0 usa default: 10s)")]
    public float constructionTimeSeconds = 0f;

    [Tooltip("Il GameObject 3D (figlio) da attivare per questo livello (es. Level_1)")]
    public GameObject visualModel;

    public float GetConstructionTime(int fallbackIndex = 0)
    {
        if (constructionTimeSeconds > 0) return constructionTimeSeconds;
        return 10f;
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
            case 0: return 500;
            case 1: return 75;
            case 2: return 350;
            default: return 500;
        }
    }

    public string GetEffectiveDescription(int fallbackIndex = 0)
    {
        if (!string.IsNullOrEmpty(stageDescription)) return stageDescription;

        switch (fallbackIndex)
        {
            case 0: return "Livello 1/3: Costruisci il primo molo orbitale per le sonde. Diventa il punto di lancio e attracco nello spazio (1 Sonda disponibile, -5% durata voli).";
            case 1: return "Livello 2/3: Raddoppia i condotti di attracco e rifornimento pressurizzato. Sblocca la 2ª sonda in baia (-10% durata voli).";
            case 2: return "Livello 3/3: Hangar Dock Sonde completo a 3 bracci di lancio. Sblocca la 3ª sonda in baia (-15% durata voli).";
            default: return "Espansione molo di lancio sonde.";
        }
    }
}

/// <summary>
/// Gestore 3D dedicato al Dock delle Sonde (situato sotto AAA_Orbital_Structures -> Dock).
/// Gestisce i 3 livelli visivi (Level_1, Level_2, Level_3) e i relativi costi e valute
/// (Energia o Iridio Puro) configurabili direttamente dall'Inspector di Unity.
/// Fornisce inoltre i punti di lancio e attracco fisici (pad) per le sonde spaziali:
/// - Livello 1: 1 sonda disponibile (Pad 1)
/// - Livello 2: 2 sonde disponibili (Pad 1 e 2)
/// - Livello 3: 3 sonde in baia (Pad 1, 2 e 3)
/// </summary>
public class OrbitalDockManager : MonoBehaviour
{
    public static OrbitalDockManager Instance
    {
        get
        {
            if (_instance != null) return _instance;
            if (_isApplicationQuitting) return null;
            _instance = FindFirstObjectByType<OrbitalDockManager>();
            if (_instance == null)
            {
                // Cerca il GameObject "Dock" nella scena o sotto AAA_Orbital_Structures
                GameObject dockGO = GameObject.Find("Dock");
                if (dockGO == null)
                {
                    GameObject root = GameObject.Find("AAA_Orbital_Structures");
                    if (root != null)
                    {
                        Transform dockT = root.transform.Find("Dock");
                        if (dockT != null) dockGO = dockT.gameObject;
                    }
                }

                if (dockGO != null)
                {
                    _instance = dockGO.AddComponent<OrbitalDockManager>();
                }
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static OrbitalDockManager _instance;
    private static bool _isApplicationQuitting = false;

    [Header("Progressione Dock Sonde")]
    [Tooltip("Configura qui i 3 livelli del Dock (prezzo, valuta Energia/Iridio e modello 3D).")]
    public List<DockStage> dockStages = new List<DockStage>();

    private int _currentActiveLevel = 0; // 0 = non costruito, 1..3 = livelli attivi

    public int CurrentActiveLevel => _currentActiveLevel;

    /// <summary>
    /// Restituisce true se almeno il primo livello del dock è stato generato ed è attualmente attivo.
    /// </summary>
    public bool HasActiveDock => _currentActiveLevel > 0;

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
        // Sincronizza con OrbitalStationManager se già attivo
        int savedLevel = 0;
        if (OrbitalStationManager.Instance != null)
        {
            savedLevel = OrbitalStationManager.Instance.GetPieceLevel("probe_dock");
        }

        if (savedLevel > 0)
        {
            UpdateVisuals(savedLevel);
        }
        else
        {
            _currentActiveLevel = 0;
            DisableAllModels();
            SyncProbeSlots();
        }
    }

    /// <summary>
    /// Attiva il modello 3D corrispondente al livello raggiunto (1 = Level_1, 2 = Level_2, 3 = Level_3).
    /// Se level == 0, tutti i modelli sono disattivati.
    /// Sincronizza automaticamente il numero di sonde disponibili (1 con dock 1, 2 con dock 2, 3 con dock 3).
    /// </summary>
    public void UpdateVisuals(int level)
    {
        _currentActiveLevel = level;
        DisableAllModels();

        if (level >= 1 && level <= dockStages.Count)
        {
            var stage = dockStages[level - 1];
            if (stage != null && stage.visualModel != null)
            {
                stage.visualModel.SetActive(true);
            }
        }

        SyncProbeSlots();
    }

    /// <summary>
    /// Sincronizza gli slot sonda in DroneManager e HangarUI.
    /// </summary>
    public void SyncProbeSlots()
    {
        if (StationBonuses.Instance != null)
        {
            StationBonuses.Instance.ApplyAllBonuses();
        }
        else if (DroneManager.Instance != null)
        {
            int slots = (_currentActiveLevel <= 0) ? 0 : (_currentActiveLevel == 1 ? 1 : (_currentActiveLevel == 2 ? 2 : 3));
            DroneManager.Instance.unlockedSlots = slots;
            if (HangarUI.Instance != null)
            {
                HangarUI.Instance.RefreshDronesTab();
            }
            if (HolographicMap3DController.Instance != null)
            {
                HolographicMap3DController.Instance.RefreshProbeDockImmediate();
            }
        }
    }

    /// <summary>
    /// Restituisce la lista ordinata dei pad fisici (condotti Spaceship_Dock_Pipe_*)
    /// appartenenti al livello di dock attualmente attivo.
    /// </summary>
    public List<Transform> GetActiveDockPads()
    {
        var pads = new List<Transform>();
        if (_currentActiveLevel < 1 || _currentActiveLevel > dockStages.Count) return pads;

        var stage = dockStages[_currentActiveLevel - 1];
        if (stage == null || stage.visualModel == null) return pads;

        Transform root = stage.visualModel.transform;

        // Raccoglie tutti i figli (es. Spaceship_Dock_Pipe_Level_1, Spaceship_Dock_Pipe_1, Spaceship_Dock_Pipe_2, ecc.)
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child != null)
            {
                pads.Add(child);
            }
        }

        // Se non ci sono figli, usa il root del modello stesso
        if (pads.Count == 0)
        {
            pads.Add(root);
        }

        return pads;
    }

    /// <summary>
    /// Restituisce il pad associato allo slot specificato (0 -> Pad 1, 1 -> Pad 2, 2 -> Pad 3).
    /// Se slotIndex non corrisponde o è -1, restituisce un pad casuale tra quelli attivi.
    /// </summary>
    public Transform GetPadForSlot(int slotIndex = -1)
    {
        var pads = GetActiveDockPads();
        if (pads == null || pads.Count == 0) return null;

        if (slotIndex >= 0 && slotIndex < pads.Count && pads[slotIndex] != null)
        {
            return pads[slotIndex];
        }

        int randIdx = Random.Range(0, pads.Count);
        return pads[randIdx];
    }

    /// <summary>
    /// Restituisce un pad casuale tra quelli disponibili nel livello attuale.
    /// </summary>
    public Transform GetRandomPad()
    {
        return GetPadForSlot(-1);
    }

    /// <summary>
    /// Attiva il lieve impulso luminoso interno sul pad al lancio della sonda.
    /// </summary>
    public void NotifyPadLaunch(Transform pad, float duration = 2.4f)
    {
        if (pad == null) return;
        ProbeDockBayController bay = pad.GetComponent<ProbeDockBayController>();
        if (bay == null) bay = pad.GetComponentInChildren<ProbeDockBayController>();
        if (bay != null)
        {
            bay.TriggerTransitPulse(duration);
        }
    }

    /// <summary>
    /// Attiva il lieve impulso luminoso interno sul pad durante l'arrivo della sonda.
    /// </summary>
    public void NotifyPadLanding(Transform pad, float duration = 4.0f)
    {
        if (pad == null) return;
        ProbeDockBayController bay = pad.GetComponent<ProbeDockBayController>();
        if (bay == null) bay = pad.GetComponentInChildren<ProbeDockBayController>();
        if (bay != null)
        {
            bay.TriggerTransitPulse(duration);
        }
    }

    /// <summary>
    /// Calcola il vettore di inerzia (velocità tangenziale) della stazione spaziale
    /// sul pad specificato, per trasferire la spinta orbitale al decollo.
    /// </summary>
    public Vector3 GetPadDriftVelocity(Transform pad)
    {
        if (pad == null) return Vector3.zero;

        OrbitalStructure orbitStruct = pad.GetComponentInParent<OrbitalStructure>();
        if (orbitStruct == null) orbitStruct = GetComponentInParent<OrbitalStructure>();
        if (orbitStruct == null) orbitStruct = FindFirstObjectByType<OrbitalStructure>();

        if (orbitStruct != null)
        {
            Vector3 planetCenter = orbitStruct.planetTarget != null ? orbitStruct.planetTarget.position : Vector3.zero;
            Vector3 directionFromCenter = (pad.position - planetCenter).normalized;
            Vector3 tangentialDir = Vector3.Cross(orbitStruct.orbitAxis, directionFromCenter).normalized;

            if (orbitStruct.orbitSpeed < 0) tangentialDir = -tangentialDir;

            float angularVelocityRads = Mathf.Abs(orbitStruct.orbitSpeed) * Mathf.Deg2Rad;
            float linearSpeed = angularVelocityRads * orbitStruct.orbitDistance;

            return tangentialDir * linearSpeed;
        }

        return Vector3.zero;
    }

    public void DisableAllModels()
    {
        for (int i = 0; i < dockStages.Count; i++)
        {
            if (dockStages[i] != null && dockStages[i].visualModel != null)
            {
                dockStages[i].visualModel.SetActive(false);
            }
        }
    }

    private void EnsureStagesConfigured()
    {
        if (dockStages.Count == 0)
        {
            PopulateDefaultDockEconomics();
        }
        else
        {
            AutoAssignChildModelsIfMissing();
        }
    }

    [ContextMenu("Compila Dati Predefiniti Dock (3 Livelli)")]
    public void PopulateDefaultDockEconomics()
    {
        string[] defaultNames = { "Dock Sonde - Livello 1", "Dock Sonde - Livello 2", "Dock Sonde - Livello 3" };
        string[] defaultCosts = { "500", "75", "350" };
        StationPieceCurrency[] defaultCurrencies = { StationPieceCurrency.Energy, StationPieceCurrency.PureIridium, StationPieceCurrency.PureIridium };
        string[] defaultIcons = { "probe_dock", "iridium", "iridium" };

        if (dockStages.Count < 3)
        {
            while (dockStages.Count < 3) dockStages.Add(new DockStage());
        }

        for (int i = 0; i < 3; i++)
        {
            var s = dockStages[i];
            if (string.IsNullOrEmpty(s.stageName)) s.stageName = defaultNames[i];
            if (string.IsNullOrEmpty(s.stageDescription)) s.stageDescription = s.GetEffectiveDescription(i);
            s.currency = defaultCurrencies[i];
            if (string.IsNullOrEmpty(s.cost)) s.cost = defaultCosts[i];
            if (string.IsNullOrEmpty(s.iconName)) s.iconName = defaultIcons[i];
            if (s.constructionTimeSeconds <= 0f) s.constructionTimeSeconds = i == 0 ? 25f : 180f;
        }

        AutoAssignChildModelsIfMissing();
    }

    private void AutoAssignChildModelsIfMissing()
    {
        // Cerca i figli "Level_1", "Level_2", "Level_3" sotto Dock o nell'oggetto corrente
        for (int i = 0; i < dockStages.Count && i < 3; i++)
        {
            if (dockStages[i].visualModel == null)
            {
                string childName = $"Level_{i + 1}";
                Transform child = transform.Find(childName);
                if (child == null)
                {
                    Transform dockChild = transform.Find("Dock");
                    if (dockChild != null) child = dockChild.Find(childName);
                }
                if (child != null)
                {
                    dockStages[i].visualModel = child.gameObject;
                }
            }
        }
    }
}
