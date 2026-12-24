using System;
using UnityEngine;
using BreakInfinity;

/// <summary>
/// Punto di consultazione e gestione centralizzata dei bonus permanenti forniti dai moduli
/// della Stazione Orbitale ("Space Inc.").
/// I moduli costruiti vengono conservati durante il Trasferimento Orbitale (Prestigio)
/// e applicano i loro modificatori al nuovo pianeta:
/// 1. Baia Logistica: riduzione della durata dei voli delle sonde (DroneManager).
/// 2. Modulo Comunicazione: numero massimo di slot sonda attivi disponibili.
/// 3. Laboratorio Orbitale: moltiplicatore globale alla produzione di Energia planetaria a terra.
/// </summary>
public class StationBonuses : MonoBehaviour
{
    public static StationBonuses Instance
    {
        get
        {
            if (_isApplicationQuitting) return null;
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<StationBonuses>();
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static StationBonuses _instance;
    private static bool _isApplicationQuitting = false;

    [Header("--- LIVELLI MODULI STAZIONE ORBITALE ---")]
    [Tooltip("Livello del modulo Baia Logistica (riduce la durata dei voli delle sonde).")]
    [SerializeField] private int logisticsBayLevel = 1;

    [Tooltip("Livello del modulo Comunicazione (determina il numero di slot sonda disponibili).")]
    [SerializeField] private int communicationModuleLevel = 1;

    [Tooltip("Livello del modulo Laboratorio Orbitale (moltiplicatore globale energia a terra).")]
    [SerializeField] private int orbitalLabLevel = 1;

    [Tooltip("Livello del modulo Deposito Vault Iridio Orbitale (moltiplicatore rendita Iridio).")]
    [SerializeField] private int vaultLevel = 0;

    [Tooltip("Livello dei motori della stazione spaziale.")]
    [SerializeField] private int stationEnginesLevel = 0;

    [Tooltip("Livello del modulo Super Condensatore Orbitante (aumenta la capacità offline).")]
    [SerializeField] private int condenserLevel = 0;

    [Header("--- PARAMETRI BONUS: DEPOSITO VAULT IRIDIO ---")]
    [Tooltip("Bonus percentuale alla resa di Iridio (sonde, colonie e asteroidi) per ciascun livello (es. 0.25 = +25% per livello).")]
    [SerializeField] private float vaultIridiumBonusPerLevel = 0.25f;

    [Header("--- PARAMETRI BONUS: SUPER CONDENSATORE ORBITANTE ---")]
    [Tooltip("Bonus percentuale alla capacità massima di accumulo offline per ciascun livello (es. 0.25 = +25% per livello).")]
    [SerializeField] private float condenserOfflineBonusPerLevel = 0.25f;

    [Tooltip("Supporto alla dissipazione termica passiva per ciascun livello del Super Condensatore (es. 0.0005 per livello).")]
    [SerializeField] private float condenserCoolingBonusPerLevel = 0.0005f;

    [Header("--- PARAMETRI BONUS: BAIA LOGISTICA ---")]
    [Tooltip("Percentuale di riduzione della durata del volo per ciascun livello dopo il primo (es. 0.05 = 5%).")]
    [Range(0.01f, 0.5f)]
    [SerializeField] private float durationReductionPerLevel = 0.05f;

    [Tooltip("Moltiplicatore minimo consentito per la durata del volo (es. 0.20 = durata massima ridotta all'80%).")]
    [Range(0.05f, 1f)]
    [SerializeField] private float minDurationMultiplier = 0.20f;

    [Header("--- PARAMETRI BONUS: LABORATORIO ORBITALE ---")]
    [Tooltip("Moltiplicatore di produzione energia aggiuntivo per ciascun livello dopo il primo (es. 0.25 = +25% per livello).")]
    [SerializeField] private double energyMultiplierBonusPerLevel = 0.25;

    [Header("--- PARAMETRI BONUS: ANELLO ORBITALE ---")]
    [Tooltip("Moltiplicatore aggiuntivo per ciascun segmento dell'anello costruito (+15% per segmento).")]
    [SerializeField] private double ringBonusPerSegment = 0.15;

    [Tooltip("Moltiplicatore speciale per anello completo a 360 gradi (es. 2.0 = raddoppio globale).")]
    [SerializeField] private double completedRingBonusMultiplier = 2.0;

    #region Proprieta' Pubbliche
    public int LogisticsBayLevel => logisticsBayLevel;
    public int CommunicationModuleLevel => communicationModuleLevel;
    public int OrbitalLabLevel => orbitalLabLevel;
    public int VaultLevel => vaultLevel;
    public int StationEnginesLevel => stationEnginesLevel;
    public int CondenserLevel => condenserLevel;

    /// <summary>
    /// Calcola il moltiplicatore alla resa e alla rendita di Iridio (colonie ed asteroidi)
    /// fornito dal modulo Deposito Vault Iridio Orbitale.
    /// </summary>
    public float GetVaultIridiumMultiplier()
    {
        int effectiveLevel = Mathf.Max(0, vaultLevel);
        return 1.0f + (effectiveLevel * vaultIridiumBonusPerLevel);
    }

    /// <summary>
    /// Calcola il moltiplicatore alla capacità massima offline fornito dal Super Condensatore Orbitante.
    /// </summary>
    public float GetCondenserOfflineMultiplier()
    {
        int effectiveLevel = Mathf.Max(0, condenserLevel);
        return 1.0f + (effectiveLevel * condenserOfflineBonusPerLevel);
    }

    /// <summary>
    /// Calcola il bonus alla dissipazione termica passiva (Q_out) fornito dal Super Condensatore Orbitante.
    /// </summary>
    public float GetCondenserCoolingBonus()
    {
        int effectiveLevel = Mathf.Max(0, condenserLevel);
        return effectiveLevel * condenserCoolingBonusPerLevel;
    }
    #endregion

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        _isApplicationQuitting = false;
    }

    private void OnApplicationQuit()
    {
        _isApplicationQuitting = true;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void Start()
    {
        ApplyAllBonuses();
    }

    /// <summary>
    /// Calcola il moltiplicatore di durata dei voli delle sonde fornito dalla Baia Logistica.
    /// Valore compreso tra [minDurationMultiplier, 1.0f].
    /// </summary>
    public float GetProbeDurationMultiplier()
    {
        int effectiveLevel = Mathf.Max(1, logisticsBayLevel);
        float reduction = (effectiveLevel - 1) * durationReductionPerLevel;
        return Mathf.Max(minDurationMultiplier, 1.0f - reduction);
    }

    /// <summary>
    /// Calcola il numero massimo di slot sonda attivi disponibili in base al Dock delle Sonde:
    /// - Livello 0: 0 sonde disponibili (Hangar bloccato fino alla costruzione del Dock Liv. 1).
    /// - Livello 1: 1 sonda disponibile.
    /// - Livello 2: 2 sonde disponibili.
    /// - Livello 3: 3 sonde in baia.
    /// </summary>
    public int GetTotalProbeSlots()
    {
        int dockLevel = 0;
        if (OrbitalDockManager.Instance != null && OrbitalDockManager.Instance.HasActiveDock)
        {
            dockLevel = OrbitalDockManager.Instance.CurrentActiveLevel;
        }
        else if (OrbitalStationManager.ActiveInstance != null)
        {
            dockLevel = OrbitalStationManager.ActiveInstance.GetPieceLevel("probe_dock");
        }

        if (dockLevel <= 0) return 0;
        if (dockLevel == 1) return 1;
        if (dockLevel == 2) return 2;
        return 3;
    }

    private static readonly double[] RingTierSegmentMultipliers = { 1.15, 1.52, 1.65, 1.74, 1.83 };
    private static readonly double[] RingTierClosureMultipliers = { 3.0, 4.5, 5.5, 7.0, 14.0 };

    public static double GetRingTierSegmentMultiplier(int tier)
    {
        if (tier >= 0 && tier < RingTierSegmentMultipliers.Length)
            return RingTierSegmentMultipliers[tier];
        return 1.83;
    }

    public static double GetRingTierClosureMultiplier(int tier)
    {
        if (tier >= 0 && tier < RingTierClosureMultipliers.Length)
            return RingTierClosureMultipliers[tier];
        return 14.0;
    }

    /// <summary>
    /// Calcola il moltiplicatore globale cumulativo generato dall'Anello Orbitale costruito attorno al pianeta:
    /// cresce in modo moltiplicativo segmento dopo segmento su 40 stadi (5 Tier x 8) fino a ~3.68e11 (~11.57 log10 = 30% della progressione) alla chiusura di Mk V
    /// e scala su Produzione Energia e Logistica insieme.
    /// </summary>
    public double GetOrbitalRingMultiplier()
    {
        int builtSegments = 0;
        if (OrbitalStationManager.Instance != null)
        {
            builtSegments = OrbitalStationManager.Instance.GetBuiltRingSegmentsCount();
        }
        else if (OrbitalMegastructureManager.Instance != null)
        {
            builtSegments = OrbitalMegastructureManager.Instance.CurrentActiveStageIndex + 1;
        }

        return CalculateOrbitalRingMultiplierForStages(builtSegments);
    }

    public static double CalculateOrbitalRingMultiplierForStages(int builtSegments)
    {
        if (builtSegments <= 0) return 1.0;

        const int stagesPerTier = OrbitalMegastructureManager.StagesPerTier;
        int tierCount = (builtSegments + stagesPerTier - 1) / stagesPerTier;
        double totalMultiplier = 1.0;

        for (int tier = 0; tier < tierCount; tier++)
        {
            int segmentsInTier = Mathf.Clamp(builtSegments - (tier * stagesPerTier), 0, stagesPerTier);
            if (segmentsInTier <= 0) break;

            double segMult = GetRingTierSegmentMultiplier(tier);
            double tierMult = Math.Pow(segMult, segmentsInTier);

            if (segmentsInTier >= stagesPerTier)
            {
                tierMult *= GetRingTierClosureMultiplier(tier);
            }

            totalMultiplier *= tierMult;
        }

        return totalMultiplier;
    }

    /// <summary>
    /// Calcola il moltiplicatore globale alla produzione di energia planetaria fornito dalla Stazione Spaziale.
    /// </summary>
    public double GetEnergyProductionMultiplier()
    {
        int effectiveLevel = Mathf.Max(1, orbitalLabLevel);
        double labMultiplier = 1.0 + ((effectiveLevel - 1) * energyMultiplierBonusPerLevel);
        return labMultiplier * GetOrbitalRingMultiplier();
    }

    /// <summary>
    /// Calcola il moltiplicatore alla capacità logistica fornito dall'Anello Orbitale
    /// (sincronizzato con la produzione energetica per evitare saturazioni improvvise).
    /// </summary>
    public double GetLogisticsMultiplier()
    {
        return GetOrbitalRingMultiplier();
    }

    /// <summary>
    /// Applica attivamente tutti i bonus della stazione orbitale ai sistemi di gioco:
    /// - Aggiorna gli slot sonda in DroneManager
    /// - Ricalcola i caps e il reddito in GameManager
    /// </summary>
    public void ApplyAllBonuses()
    {
        // 1. Modulo Comunicazione -> Configura slot sonde e teorie in DroneManager
        if (DroneManager.Instance != null)
        {
            DroneManager.Instance.unlockedSlots = GetTotalProbeSlots();
            DroneManager.Instance.SyncMaxActiveTheories();
            if (HangarUI.Instance != null)
            {
                HangarUI.Instance.RefreshDronesTab();
            }
            if (HolographicMap3DController.Instance != null)
            {
                HolographicMap3DController.Instance.RefreshProbeDockImmediate();
            }
        }

        // 2. Laboratorio Orbitale -> Ricalcola produzione in GameManager
        if (GameManager.Instance != null)
        {
            GameManager.Instance.UpdateCapsFromResearch();
        }

        Debug.Log($"[StationBonuses] Bonus Stazione applicati. Durata Sonde: x{GetProbeDurationMultiplier():F2}, Slot Sonde: {GetTotalProbeSlots()}, Molt. Energia: x{GetEnergyProductionMultiplier():F2}");
    }

    /// <summary>
    /// Configura direttamente i livelli dei moduli della stazione (utile per test o caricamenti manuali).
    /// </summary>
    public void SetModuleLevels(int logistics, int communication, int lab, int vault = 0, int condenser = 0)
    {
        logisticsBayLevel = Mathf.Max(1, logistics);
        communicationModuleLevel = Mathf.Max(1, communication);
        orbitalLabLevel = Mathf.Max(1, lab);
        vaultLevel = Mathf.Max(0, vault);
        condenserLevel = Mathf.Max(0, condenser);
        ApplyAllBonuses();
    }

    public void UpgradeLogisticsBay(int levels = 1)
    {
        logisticsBayLevel = Mathf.Max(1, logisticsBayLevel + levels);
        ApplyAllBonuses();
    }

    public void UpgradeCommunicationModule(int levels = 1)
    {
        communicationModuleLevel = Mathf.Max(1, communicationModuleLevel + levels);
        ApplyAllBonuses();
    }

    public void UpgradeOrbitalLab(int levels = 1)
    {
        orbitalLabLevel = Mathf.Max(1, orbitalLabLevel + levels);
        ApplyAllBonuses();
    }

    public void UpgradeVault(int levels = 1)
    {
        vaultLevel = Mathf.Max(0, vaultLevel + levels);
        ApplyAllBonuses();
    }

    public void SetVaultLevel(int level)
    {
        vaultLevel = Mathf.Max(0, level);
        ApplyAllBonuses();
    }

    public void UpgradeCondenser(int levels = 1)
    {
        condenserLevel = Mathf.Max(0, condenserLevel + levels);
        ApplyAllBonuses();
    }

    public void SetCondenserLevel(int level)
    {
        condenserLevel = Mathf.Max(0, level);
        ApplyAllBonuses();
    }

    public void UpgradeStationEngines(int level)
    {
        stationEnginesLevel = Mathf.Max(stationEnginesLevel, level);
        ApplyAllBonuses();
    }

    #region Serializzazione SaveData
    public void SaveData(SaveData data)
    {
        if (data == null) return;
        data.stationLogisticsBayLevel = logisticsBayLevel;
        data.stationCommunicationLevel = communicationModuleLevel;
        data.stationOrbitalLabLevel = orbitalLabLevel;
        data.stationVaultLevel = vaultLevel;
        data.stationCondenserLevel = condenserLevel;
    }

    public void LoadData(SaveData data)
    {
        if (data == null) return;
        if (data.stationLogisticsBayLevel > 0) logisticsBayLevel = data.stationLogisticsBayLevel;
        if (data.stationCommunicationLevel > 0) communicationModuleLevel = data.stationCommunicationLevel;
        if (data.stationOrbitalLabLevel > 0) orbitalLabLevel = data.stationOrbitalLabLevel;
        if (data.stationVaultLevel >= 0) vaultLevel = data.stationVaultLevel;
        if (data.stationCondenserLevel >= 0) condenserLevel = data.stationCondenserLevel;
        if (OrbitalStationManager.Instance != null) stationEnginesLevel = OrbitalStationManager.Instance.GetPieceLevel("station_engines");

        ApplyAllBonuses();
    }
    #endregion
}
