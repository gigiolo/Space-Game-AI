// --- File: _Scripts\Managers\DroneManager.cs ---
using UnityEngine;
using System;
using System.Collections.Generic;
using BreakInfinity;
using System.Text;

public class DroneManager : MonoBehaviour
{
    public static DroneManager Instance { get; private set; }

    [Header("Database (Assegna da Editor)")]
    public List<SectorTargetSO> allSectors;
    public List<PhysicalTheorySO> allTheories;

    [Header("Eventi di Volo (Assegna da Editor)")]
    [SerializeField] private List<ProbeFlightEventSO> availableFlightEvents = new List<ProbeFlightEventSO>();
    public List<ProbeFlightEventSO> AvailableFlightEvents => availableFlightEvents;

    [Header("Visuals (Assegna da Editor)")]
    public SpaceshipFlight droneLaunchPrefab;
    public SpaceshipLanding droneLandingPrefab;
    public float droneScale = 0.3f;

    [Header("Allineamento Asse Dock")]
    [Tooltip("Modalità direzione: Bidirezionale (entrambi i versi Up_Y e Down_Y a caso 50/50), Solo Up_Y, o Solo Down_Y.")]
    public DockDirectionMode directionMode = DockDirectionMode.Bidirezionale_Casuale;

    [Tooltip("Specifica quale asse locale dei pad rappresenta la direzione perpendicolare (Freccia Verde = Up_Y).")]
    public DockAxis dockAxis = DockAxis.Up_Y;
    public bool invertDirection = false;

    [Header("Impostazioni Hangar & Teorie")]
    public int unlockedSlots = 0; 
    public const int BASE_ACTIVE_THEORY_SLOTS = 0;
    public const int MAX_ACTIVE_THEORY_SLOTS = 5;
    public int maxActiveTheories = BASE_ACTIVE_THEORY_SLOTS; 

    // --- Eventi Colonizzazione & Avamposti ---
    public event Action<SectorTargetSO> OnSectorColonized;
    public event Action<string> OnSectorProgressUpdated;
    public event Action<SectorTargetSO> OnWormholeOpened;
    public event Action<SectorTargetSO, int> OnColonyShipmentDelivered;

    public class ActiveDrone
    {
        public int slotIndex;
        public SectorTargetSO targetData;
        public DateTime launchTime; 
        public DateTime returnTime;
        public bool isCompleted; 
        public string activeEventId = "";
        public string launchConditionId = "";
        public float conditionIridiumMultiplier = 1.0f;
        public float conditionScanMultiplier = 1.0f;
        public float theoryDurationMultiplier = 1.0f;
        public DroneMissionType missionType = DroneMissionType.Exploration;
        
        [NonSerialized] public bool isLanding; 
        [NonSerialized] public float landingTimeoutTimer;
        [NonSerialized] public bool hasNotifiedArrival;
        [NonSerialized] public bool hasTriggeredLaunchVFX;
        [NonSerialized] public bool hasPendingResult;
        [NonSerialized] public DroneTripResult pendingResult;
        [NonSerialized] public int pendingScanSteps;
    }

    public class RuntimeTheory
    {
        public int level = 0; 
        public int accumulatedData = 0;
    }

    public List<ActiveDrone> activeDrones = new List<ActiveDrone>();
    public Dictionary<string, RuntimeTheory> theoryDatabase = new Dictionary<string, RuntimeTheory>();
    public List<string> activeTheoryIDs = new List<string>();
    public static event System.Action<int> OnTheoryDataReceived;
    public static event System.Action<int, List<TheoryRarity>> OnTheoryDataTransfer;
    public static event System.Action OnTheoriesVisualStateChanged;
    private readonly Dictionary<string, PhysicalTheorySO> _theoryByIdLookup = new Dictionary<string, PhysicalTheorySO>();
    private List<PhysicalTheorySO> _theoryLookupSourceList;
    private int _theoryLookupBuiltCount = -1; 
    public Dictionary<string, SectorProgressSaveData> sectorDatabase = new Dictionary<string, SectorProgressSaveData>();

    public ProbeFlightEventSO GetEventById(string id)
    {
        if (string.IsNullOrEmpty(id) || availableFlightEvents == null) return null;
        return availableFlightEvents.Find(e => e != null && e.eventId == id);
    }

    private ProbeFlightEventSO RollRandomFlightEvent()
    {
        if (availableFlightEvents == null || availableFlightEvents.Count == 0) return null;

        float totalWeight = 0f;
        for (int i = 0; i < availableFlightEvents.Count; i++)
        {
            var ev = availableFlightEvents[i];
            if (ev != null && ev.probabilityWeight > 0f)
            {
                totalWeight += ev.probabilityWeight;
            }
        }

        if (totalWeight <= 0f) return null;

        float roll = UnityEngine.Random.Range(0f, totalWeight);
        float cumulative = 0f;

        for (int i = 0; i < availableFlightEvents.Count; i++)
        {
            var ev = availableFlightEvents[i];
            if (ev != null && ev.probabilityWeight > 0f)
            {
                cumulative += ev.probabilityWeight;
                if (roll <= cumulative)
                {
                    return ev;
                }
            }
        }

        return availableFlightEvents[0];
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) Destroy(gameObject);
        else 
        {
            Instance = this;
            if (availableFlightEvents == null || availableFlightEvents.Count == 0)
            {
                ProbeFlightEventSO[] loaded = Resources.LoadAll<ProbeFlightEventSO>("ProbeFlightEvents");
                if (loaded != null && loaded.Length > 0)
                {
                    availableFlightEvents = new List<ProbeFlightEventSO>(loaded);
                }
            }

            // Assicura che allSectors contenga tutte le destinazioni universali da Resources (pulendo eventuali riferimenti nulli)
            if (allSectors != null)
            {
                allSectors.RemoveAll(s => s == null);
            }
            SectorTargetSO[] loadedSectors = Resources.LoadAll<SectorTargetSO>("Sectors");
            if (loadedSectors != null && loadedSectors.Length > 0)
            {
                if (allSectors == null || allSectors.Count == 0)
                {
                    allSectors = new List<SectorTargetSO>(loadedSectors);
                }
                else
                {
                    HashSet<string> existingIds = new HashSet<string>();
                    for (int i = 0; i < allSectors.Count; i++)
                    {
                        if (allSectors[i] != null && !string.IsNullOrEmpty(allSectors[i].id))
                            existingIds.Add(allSectors[i].id);
                    }
                    for (int i = 0; i < loadedSectors.Length; i++)
                    {
                        if (loadedSectors[i] != null && !string.IsNullOrEmpty(loadedSectors[i].id) && !existingIds.Contains(loadedSectors[i].id))
                        {
                            allSectors.Add(loadedSectors[i]);
                            existingIds.Add(loadedSectors[i].id);
                        }
                    }
                }
            }

            // Assicura che allTheories contenga tutte le teorie fisiche da Resources (es. Theory_Cooling_01)
            if (allTheories != null)
            {
                allTheories.RemoveAll(t => t == null);
            }
            PhysicalTheorySO[] loadedTheories = Resources.LoadAll<PhysicalTheorySO>("Physical_Theory");
            if (loadedTheories != null && loadedTheories.Length > 0)
            {
                if (allTheories == null || allTheories.Count == 0)
                {
                    allTheories = new List<PhysicalTheorySO>(loadedTheories);
                }
                else
                {
                    HashSet<string> existingTheoryIds = new HashSet<string>();
                    for (int i = 0; i < allTheories.Count; i++)
                    {
                        if (allTheories[i] != null && !string.IsNullOrEmpty(allTheories[i].id))
                            existingTheoryIds.Add(allTheories[i].id);
                    }
                    for (int i = 0; i < loadedTheories.Length; i++)
                    {
                        if (loadedTheories[i] != null && !string.IsNullOrEmpty(loadedTheories[i].id) && !existingTheoryIds.Contains(loadedTheories[i].id))
                        {
                            allTheories.Add(loadedTheories[i]);
                            existingTheoryIds.Add(loadedTheories[i].id);
                        }
                    }
                }
            }
        }
    }

    private void Start()
    {
        if (StationBonuses.Instance != null)
        {
            unlockedSlots = StationBonuses.Instance.GetTotalProbeSlots();
        }

        SyncMaxActiveTheories();
        EnsureProbeMissionHUD();
        StartCoroutine(CheckTheoriesNotificationStartupRoutine());
    }

    private void EnsureProbeMissionHUD()
    {
        if (ProbeMissionHUDManager.Instance == null)
        {
            var existing = FindFirstObjectByType<ProbeMissionHUDManager>(FindObjectsInactive.Include);
            if (existing == null)
            {
                GameObject hudObj = new GameObject("ProbeMissionHUDManager");
                hudObj.AddComponent<ProbeMissionHUDManager>();
            }
        }
    }

    private System.Collections.IEnumerator CheckTheoriesNotificationStartupRoutine()
    {
        yield return null;
        CheckAllTheoriesDevelopmentNotifications();
    }

    private void Update()
    {
        if (GameManager.Instance == null) return;

        UpdateActiveDrones();
        UpdateColonies(Time.deltaTime);
    }

    private void UpdateActiveDrones()
    {
        DateTime now = DateTime.UtcNow;
        for (int i = 0; i < activeDrones.Count; i++)
        {
            var drone = activeDrones[i];

            if (!drone.hasTriggeredLaunchVFX)
            {
                drone.hasTriggeredLaunchVFX = true;
                SpawnVisualDroneLaunch(drone.slotIndex);
            }

            if (!drone.isCompleted && !drone.isLanding && now >= drone.returnTime)
            {
                drone.isLanding = true;
                drone.landingTimeoutTimer = 0f;
                SpawnVisualDroneLanding(drone, () => 
                {
                    drone.isCompleted = true;
                    drone.isLanding = false;
                    TriggerDroneArrivalNotification(drone);
                });
            }
            else if (drone.isLanding && !drone.isCompleted)
            {
                // Failsafe timer: se l'animazione di atterraggio visivo non termina entro 8 secondi,
                // sblocca forzatamente il drone e invia la notifica
                drone.landingTimeoutTimer += Time.deltaTime;
                if (drone.landingTimeoutTimer >= 8.0f)
                {
                    Debug.LogWarning($"<color=yellow>[DroneManager]</color> Failsafe attivato su drone slot {drone.slotIndex}: atterraggio completato per timeout.");
                    drone.isCompleted = true;
                    drone.isLanding = false;
                    TriggerDroneArrivalNotification(drone);
                }
            }
            else if (drone.isCompleted && !drone.hasNotifiedArrival)
            {
                TriggerDroneArrivalNotification(drone);
            }
        }
    }

    public const string DRONE_ARRIVAL_NOTIF_PREFIX = "DRONE_ARRIVAL_SLOT_";

    public static string GetDroneArrivalNotificationId(int slotIndex) => $"{DRONE_ARRIVAL_NOTIF_PREFIX}{slotIndex}";

    /// <summary>
    /// Rimuove la notifica di arrivo della sonda per lo slot specificato (riavvolgendo l'animazione di comparsa).
    /// </summary>
    public void DismissDroneArrivalNotification(int slotIndex)
    {
        if (NotificationManager.Instance != null && slotIndex >= 0)
        {
            NotificationManager.Instance.DismissNotification(GetDroneArrivalNotificationId(slotIndex));
        }
    }

    /// <summary>
    /// Rimuove tutte le notifiche di arrivo sonde attive (ad esempio su abort o reset).
    /// </summary>
    public void DismissAllDroneArrivalNotifications()
    {
        if (NotificationManager.Instance == null) return;
        for (int i = 0; i < 16; i++)
        {
            NotificationManager.Instance.DismissNotification(GetDroneArrivalNotificationId(i));
        }
    }

    /// <summary>
    /// Genera la notifica in-app nel Notification Container per informare il giocatore del rientro della sonda.
    /// </summary>
    public void TriggerDroneArrivalNotification(ActiveDrone drone)
    {
        if (drone == null || drone.hasNotifiedArrival) return;
        if (NotificationManager.Instance == null) return;

        drone.hasNotifiedArrival = true;

        string targetName = drone.targetData != null ? drone.targetData.targetName : "Settore";
        Sprite notifIcon = NotificationManager.Instance != null 
            ? NotificationManager.Instance.GetCategoryIcon(NotificationCategory.ProbeArrival) 
            : null;

        if (notifIcon == null && NotificationManager.Instance != null)
        {
            notifIcon = NotificationManager.Instance.probeIcon;
        }

        if (notifIcon == null)
        {
            notifIcon = Resources.Load<Sprite>("Icons/satellite");
            if (notifIcon == null)
            {
                notifIcon = Resources.Load<Sprite>("satellite");
            }
        }

        string notifTitle = drone.missionType == DroneMissionType.Colonization ? "Sonda di Colonizzazione Arrivata!" 
            : (drone.missionType == DroneMissionType.Research ? "Sonda di Ricerca Rientrata!" : "Sonda Rientrata!");
        string notifDesc = drone.missionType == DroneMissionType.Colonization 
            ? $"Il modulo di colonizzazione ha raggiunto {targetName} ed è pronto per l'insediamento."
            : (drone.missionType == DroneMissionType.Research
                ? $"La sonda di ricerca ha estratto dati scientifici da {targetName} ed è rientrata alla base."
                : $"La spedizione {targetName} ha completato l'analisi ed è rientrata alla base.");

        string notifId = GetDroneArrivalNotificationId(drone.slotIndex);
        if (NotificationManager.Instance.HasNotification(notifId)) return;

        int capturedSlotIndex = drone.slotIndex;
        NotificationData notifData = new NotificationData(
            notifTitle,
            notifDesc,
            notifIcon,
            () =>
            {
                OpenDroneResultForSlot(capturedSlotIndex);
            },
            false,
            "APRI LOG",
            notifId,
            NotificationCategory.ProbeArrival
        );

        NotificationManager.Instance.SpawnNotification(notifData);
    }

    /// <summary>
    /// Apre direttamente il DroneResultPopup per la sonda indicata (saltando carosello e mappa 3D).
    /// </summary>
    public void OpenDroneResultForSlot(int slotIndex)
    {
        DismissDroneArrivalNotification(slotIndex);

        if (activeDrones == null) return;
        ActiveDrone droneData = activeDrones.Find(d => d != null && d.slotIndex == slotIndex);
        if (droneData == null) return;

        DroneResultPopup popup = FindFirstObjectByType<DroneResultPopup>(FindObjectsInactive.Include);
        if (popup != null)
        {
            if (!PrepareDroneClaim(droneData, out DroneTripResult previewResult))
            {
                return;
            }

            popup.Show(previewResult, () =>
            {
                CommitDroneClaim(droneData);
                if (ProbeMissionHUDManager.Instance != null)
                {
                    ProbeMissionHUDManager.Instance.RefreshAllProbes();
                }
                if (HolographicMap3DController.Instance != null)
                {
                    HolographicMap3DController.Instance.RefreshFlightsImmediate();
                }
            });
        }
        else
        {
            ClaimDrone(droneData, (result) =>
            {
                if (ProbeMissionHUDManager.Instance != null)
                {
                    ProbeMissionHUDManager.Instance.RefreshAllProbes();
                }
                if (HolographicMap3DController.Instance != null)
                {
                    HolographicMap3DController.Instance.RefreshFlightsImmediate();
                }
            });
        }
    }

    /// <summary>
    /// Metodo legacy mantenuto per compatibilità: apre il DroneResultPopup della prima sonda arrivata.
    /// </summary>
    public void OpenDroneStatusPanel()
    {
        if (activeDrones != null)
        {
            DateTime nowUtc = DateTime.UtcNow;
            ActiveDrone arrived = activeDrones.Find(d => d != null && (d.isCompleted || nowUtc >= d.returnTime));
            if (arrived != null)
            {
                OpenDroneResultForSlot(arrived.slotIndex);
                return;
            }
        }

        if (NotificationManager.Instance != null)
        {
            NotificationManager.Instance.DismissAllNotificationsByCategory(NotificationCategory.ProbeArrival);
        }
    }

    [ContextMenu("Test Spawn Probe Arrival Notification")]
    public void TestSpawnArrivalNotification()
    {
        SectorTargetSO dummyTarget = (allSectors != null && allSectors.Count > 0) ? allSectors[0] : null;
        ActiveDrone dummyDrone = new ActiveDrone
        {
            slotIndex = 0,
            targetData = dummyTarget,
            launchTime = DateTime.UtcNow.AddMinutes(-5),
            returnTime = DateTime.UtcNow,
            isCompleted = true,
            hasNotifiedArrival = false
        };
        TriggerDroneArrivalNotification(dummyDrone);
    }

    public void LoadData(SaveData data)
    {
        activeDrones.Clear();
        theoryDatabase.Clear();
        activeTheoryIDs.Clear();
        sectorDatabase.Clear();

        if (data.discoveredTheories != null)
        {
            foreach (var t in data.discoveredTheories)
            {
                theoryDatabase[t.id] = new RuntimeTheory { level = t.level, accumulatedData = t.accumulatedData };
            }
        }
        
        if (data.activeTheories != null) activeTheoryIDs.AddRange(data.activeTheories); 

        if (data.sectorProgresses != null)
        {
            foreach (var sp in data.sectorProgresses)
            {
                if (!string.IsNullOrEmpty(sp.sectorId))
                {
                    sectorDatabase[sp.sectorId] = new SectorProgressSaveData
                    {
                        sectorId = sp.sectorId,
                        currentScans = sp.currentScans,
                        isCompleted = sp.isCompleted,
                        currentColonizationProbes = sp.currentColonizationProbes,
                        isColonized = sp.isColonized,
                        colonyShipmentTimer = sp.colonyShipmentTimer,
                        assignedTargetSectorId = sp.assignedTargetSectorId ?? "",
                        accumulatedLocalEnergy = !string.IsNullOrEmpty(sp.accumulatedLocalEnergy) ? sp.accumulatedLocalEnergy : "0",
                        lastEnergyUpdateTimestampUTC = sp.lastEnergyUpdateTimestampUTC,
                        dysonSphereProgress = sp.dysonSphereProgress,
                        isWormholeOpen = sp.isWormholeOpen
                    };
                }
            }
        }

        if (data.activeDrones != null)
        {
            foreach (var savedDrone in data.activeDrones)
            {
                SectorTargetSO target = allSectors != null ? allSectors.Find(s => s.id == savedDrone.sectorTargetID) : null;
                if (target != null)
                {
                    long returnBin;
                    if (!long.TryParse(savedDrone.returnTimeBinary, out returnBin))
                    {
                        returnBin = DateTime.UtcNow.ToBinary();
                    }
                    long launchBin = returnBin;
                    if (!string.IsNullOrEmpty(savedDrone.launchTimeBinary))
                    {
                        long.TryParse(savedDrone.launchTimeBinary, out launchBin);
                    }
                    DateTime loadedLaunch = DateTime.FromBinary(launchBin);
                    DateTime loadedReturn = DateTime.FromBinary(returnBin);
                    DateTime nowUtc = DateTime.UtcNow;
                    if (loadedLaunch > nowUtc)
                    {
                        TimeSpan flightDur = loadedReturn > loadedLaunch ? (loadedReturn - loadedLaunch) : TimeSpan.FromSeconds(target.durationSeconds);
                        loadedLaunch = nowUtc;
                        loadedReturn = nowUtc.Add(flightDur);
                    }
                    bool timeIsUp = nowUtc >= loadedReturn;

                    activeDrones.Add(new ActiveDrone
                    {
                        slotIndex = savedDrone.slotIndex,
                        targetData = target,
                        launchTime = loadedLaunch, 
                        returnTime = loadedReturn,
                        isCompleted = timeIsUp, 
                        activeEventId = savedDrone.activeEventId ?? "",
                        launchConditionId = savedDrone.launchConditionId ?? "",
                        conditionIridiumMultiplier = savedDrone.conditionIridiumMultiplier > 0f ? savedDrone.conditionIridiumMultiplier : 1.0f,
                        conditionScanMultiplier = savedDrone.conditionScanMultiplier > 0f ? savedDrone.conditionScanMultiplier : 1.0f,
                        missionType = savedDrone.missionType,
                        isLanding = false,
                        hasTriggeredLaunchVFX = true
                    });
                }
            }
        }

        // ProcessOfflineOutposts rimosso in favore di ProcessOfflineColonies in GameManager.ProcessOfflineProgress

        if (StationBonuses.Instance != null)
        {
            unlockedSlots = StationBonuses.Instance.GetTotalProbeSlots();
        }
        maxActiveTheories = BASE_ACTIVE_THEORY_SLOTS;
        SyncMaxActiveTheories();
    }

    public void SaveData(SaveData data)
    {
        data.discoveredTheories = new List<TheorySaveData>();
        foreach (var kvp in theoryDatabase)
        {
            data.discoveredTheories.Add(new TheorySaveData { id = kvp.Key, level = kvp.Value.level, accumulatedData = kvp.Value.accumulatedData });
        }

        data.activeTheories = new List<string>(activeTheoryIDs); 

        data.sectorProgresses = new List<SectorProgressSaveData>();
        foreach (var kvp in sectorDatabase)
        {
            data.sectorProgresses.Add(new SectorProgressSaveData
            {
                sectorId = kvp.Value.sectorId,
                currentScans = kvp.Value.currentScans,
                isCompleted = kvp.Value.isCompleted,
                currentColonizationProbes = kvp.Value.currentColonizationProbes,
                isColonized = kvp.Value.isColonized,
                colonyShipmentTimer = kvp.Value.colonyShipmentTimer,
                assignedTargetSectorId = kvp.Value.assignedTargetSectorId ?? "",
                accumulatedLocalEnergy = kvp.Value.accumulatedLocalEnergy ?? "0",
                lastEnergyUpdateTimestampUTC = kvp.Value.lastEnergyUpdateTimestampUTC,
                dysonSphereProgress = kvp.Value.dysonSphereProgress,
                isWormholeOpen = kvp.Value.isWormholeOpen
            });
        }

        data.activeDrones = new List<DroneSaveData>();
        foreach (var drone in activeDrones)
        {
            if (drone.targetData != null)
            {
                data.activeDrones.Add(new DroneSaveData
                {
                    slotIndex = drone.slotIndex,
                    sectorTargetID = drone.targetData.id,
                    launchTimeBinary = drone.launchTime.ToBinary().ToString(),
                    returnTimeBinary = drone.returnTime.ToBinary().ToString(),
                    activeEventId = drone.activeEventId ?? "",
                    launchConditionId = drone.launchConditionId ?? "",
                    conditionIridiumMultiplier = drone.conditionIridiumMultiplier,
                    conditionScanMultiplier = drone.conditionScanMultiplier,
                    missionType = drone.missionType
                });
            }
        }
    }

    public bool TryUpgradeTheory(string theoryId)
    {
        if (string.IsNullOrEmpty(theoryId) || theoryDatabase == null || !theoryDatabase.ContainsKey(theoryId)) return false;

        PhysicalTheorySO info = GetTheoryDefinition(theoryId);
        if (info == null) return false;
        RuntimeTheory state = theoryDatabase[theoryId];

        // Massimo livello consentito: MAX_LEVEL (3)
        if (state.level >= PhysicalTheorySO.MAX_LEVEL) return false;

        int requiredData = info.GetDataRequiredForLevel(state.level);
        BigDouble requiredIridium = info.GetIridiumCostForLevel(state.level);

        if (state.accumulatedData >= requiredData && GameManager.Instance.PureIridium >= requiredIridium)
        {
            state.accumulatedData -= requiredData;
            GameManager.Instance.TrySpendPureIridium(requiredIridium); 
            state.level++;
            GameManager.Instance.SaveGame();
            GameManager.Instance.UpdateCapsFromResearch();
            OnTheoriesVisualStateChanged?.Invoke();

            // Rimuove la notifica per questa teoria o aggiorna se già pronta per il livello successivo
            if (NotificationManager.Instance != null)
            {
                NotificationManager.Instance.DismissTheoryReadyNotification(theoryId);
                CheckTheoryDevelopmentNotification(info);
            }

            return true;
        }
        return false;
    }

    public void CheckTheoryDevelopmentNotification(PhysicalTheorySO theory)
    {
        if (theory == null || NotificationManager.Instance == null) return;

        if (!theoryDatabase.TryGetValue(theory.id, out RuntimeTheory state)) return;

        // Se la teoria è già al massimo livello, non è più potenziabile
        if (state.level >= PhysicalTheorySO.MAX_LEVEL) return;

        int requiredData = theory.GetDataRequiredForLevel(state.level);
        if (state.accumulatedData >= requiredData)
        {
            NotificationManager.Instance.SpawnTheoryReadyNotification(theory);
        }
    }

    public void CheckAllTheoriesDevelopmentNotifications()
    {
        if (allTheories == null || NotificationManager.Instance == null) return;

        for (int i = 0; i < allTheories.Count; i++)
        {
            var theory = allTheories[i];
            if (theory != null)
            {
                CheckTheoryDevelopmentNotification(theory);
            }
        }
    }

    public bool HasAvailableSlot()
    {
        return activeDrones.Count < unlockedSlots;
    }

    public int GetFirstFreeSlotIndex()
    {
        for (int i = 0; i < unlockedSlots; i++)
        {
            if (!activeDrones.Exists(d => d.slotIndex == i))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// Forza l'interruzione immediata di tutte le sonde in volo azzerando i loro dati
    /// e scartando le ricompense pendenti. Resetta e libera tutti gli slot sonda disponibili.
    /// </summary>
    public void AbortAllActiveDrones()
    {
        if (activeDrones != null)
        {
            activeDrones.Clear();
        }

        DismissAllDroneArrivalNotifications();

        if (HangarUI.Instance != null)
        {
            HangarUI.Instance.RefreshDronesTab();
        }
    }

    public int GetTotalPassiveIridiumPerHour()
    {
        if (allSectors == null || sectorDatabase == null) return 0;
        float total = 0f;
        float vaultMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetVaultIridiumMultiplier() : 1.0f;
        float globalIri = (GameManager.Instance != null && GameManager.Instance.globalIridiumYieldMultiplier > 0)
            ? GameManager.Instance.globalIridiumYieldMultiplier
            : 1.0f;

        float tempoScale = GameManager.Instance != null ? GameManager.Instance.MainLoopTempoScale : 1.0f;

        foreach (var sector in allSectors)
        {
            if (sector != null && sectorDatabase.TryGetValue(sector.id, out var progress))
            {
                if (progress != null && progress.isColonized)
                {
                    float intervalMin = Mathf.Max(0.01f, sector.GetColonyShipmentIntervalMinutes());
                    float shipmentsPerHour = 60f / intervalMin;
                    int finalAmountPerShipment = Mathf.Max(1, Mathf.RoundToInt(sector.GetColonyShipmentIridiumAmount() * vaultMult * globalIri));
                    total += finalAmountPerShipment * shipmentsPerHour;
                }
            }
        }
        return Mathf.RoundToInt(total * tempoScale);
    }

    /// <summary>
    /// Numero di destinazioni/settori completati al 100% (interamente scansionati ed esplorati).
    /// </summary>
    public int GetExploredSectorsCount()
    {
        if (sectorDatabase == null) return 0;
        int count = 0;
        foreach (var kvp in sectorDatabase)
        {
            if (kvp.Value != null && kvp.Value.isCompleted)
            {
                count++;
            }
        }
        return count;
    }

    /// <summary>
    /// Numero di destinazioni/settori colonizzati al 100% (avamposti operativi).
    /// </summary>
    public int GetColonizedSectorsCount()
    {
        if (sectorDatabase == null) return 0;
        int count = 0;
        foreach (var kvp in sectorDatabase)
        {
            if (kvp.Value != null && kvp.Value.isColonized)
            {
                count++;
            }
        }
        return count;
    }

    /// <summary>
    /// Numero totale di destinazioni/settori configurati nel gioco.
    /// </summary>
    public int GetTotalSectorsCount()
    {
        EnsureUniversalSectorsLoaded();
        return allSectors != null ? allSectors.Count : 0;
    }

    public const int DEFAULT_MAX_TIERS = 15;
    public const float TIER_UNLOCK_COMPLETION_THRESHOLD = 0.8f;

    public List<SectorTargetSO> EnsureUniversalSectorsLoaded()
    {
        if (allSectors != null)
        {
            allSectors.RemoveAll(s => s == null);
        }

        if (allSectors == null || allSectors.Count == 0)
        {
            SectorTargetSO[] loadedSectors = Resources.LoadAll<SectorTargetSO>("Sectors");
            allSectors = loadedSectors != null ? new List<SectorTargetSO>(loadedSectors) : new List<SectorTargetSO>();
            allSectors.RemoveAll(s => s == null);
        }

        return allSectors;
    }

    public List<SectorTargetSO> GetSectorsInTier(int tier)
    {
        return GetSectorsInTier(EnsureUniversalSectorsLoaded(), tier);
    }

    public bool IsTierPopulated(int tier)
    {
        return IsTierPopulated(EnsureUniversalSectorsLoaded(), tier);
    }

    public int GetHighestPopulatedTier(int maxConfiguredTiers = DEFAULT_MAX_TIERS)
    {
        return GetHighestPopulatedTier(EnsureUniversalSectorsLoaded(), maxConfiguredTiers);
    }

    public float GetTierCompletionRatio(int tier)
    {
        return GetTierCompletionRatio(EnsureUniversalSectorsLoaded(), sectorDatabase, tier);
    }

    public int GetCompletedSectorsCountInTier(int tier)
    {
        GetTierCompletionCounts(EnsureUniversalSectorsLoaded(), sectorDatabase, tier, out int completedCount, out _);
        return completedCount;
    }

    public bool IsTierCompletedForUnlock(int tier)
    {
        return IsTierCompletedForUnlock(EnsureUniversalSectorsLoaded(), sectorDatabase, tier);
    }

    public bool IsTierUnlocked(int tier, int maxConfiguredTiers = DEFAULT_MAX_TIERS)
    {
        return IsTierUnlocked(EnsureUniversalSectorsLoaded(), sectorDatabase, tier, maxConfiguredTiers);
    }

    public bool CanNavigateToTier(int targetTier, int maxConfiguredTiers = DEFAULT_MAX_TIERS)
    {
        return CanNavigateToTier(EnsureUniversalSectorsLoaded(), sectorDatabase, targetTier, maxConfiguredTiers);
    }

    public int GetHighestUnlockedPopulatedTier(int maxConfiguredTiers = DEFAULT_MAX_TIERS)
    {
        return GetHighestUnlockedPopulatedTier(EnsureUniversalSectorsLoaded(), sectorDatabase, maxConfiguredTiers);
    }

    public static List<SectorTargetSO> GetSectorsInTier(IList<SectorTargetSO> sectors, int tier)
    {
        List<SectorTargetSO> result = new List<SectorTargetSO>();
        if (sectors == null || tier < 1) return result;

        for (int i = 0; i < sectors.Count; i++)
        {
            SectorTargetSO s = sectors[i];
            if (s != null && s.tierDistanceLevel == tier)
            {
                result.Add(s);
            }
        }
        return result;
    }

    public static bool IsTierPopulated(IList<SectorTargetSO> sectors, int tier)
    {
        if (sectors == null || tier < 1) return false;
        for (int i = 0; i < sectors.Count; i++)
        {
            SectorTargetSO s = sectors[i];
            if (s != null && s.tierDistanceLevel == tier)
            {
                return true;
            }
        }
        return false;
    }

    public static int GetHighestPopulatedTier(IList<SectorTargetSO> sectors, int maxConfiguredTiers = DEFAULT_MAX_TIERS)
    {
        if (sectors == null) return 0;
        int cap = Mathf.Max(1, maxConfiguredTiers);
        int highest = 0;
        for (int t = 1; t <= cap; t++)
        {
            if (IsTierPopulated(sectors, t))
            {
                highest = t;
            }
        }
        return highest;
    }

    public static void GetTierCompletionCounts(
        IList<SectorTargetSO> sectors,
        IReadOnlyDictionary<string, SectorProgressSaveData> db,
        int tier,
        out int completedCount,
        out int totalCount)
    {
        completedCount = 0;
        totalCount = 0;
        if (sectors == null || tier < 1) return;

        for (int i = 0; i < sectors.Count; i++)
        {
            SectorTargetSO sector = sectors[i];
            if (sector == null || sector.tierDistanceLevel != tier) continue;

            totalCount++;
            int scans = 0;
            bool isCompleted = false;
            if (db != null && !string.IsNullOrEmpty(sector.id) && db.TryGetValue(sector.id, out SectorProgressSaveData progress) && progress != null)
            {
                scans = progress.currentScans;
                isCompleted = progress.isCompleted;
            }

            if (isCompleted || scans >= Mathf.Max(1, sector.requiredScans))
            {
                completedCount++;
            }
        }
    }

    public static float GetTierCompletionRatio(
        IList<SectorTargetSO> sectors,
        IReadOnlyDictionary<string, SectorProgressSaveData> db,
        int tier)
    {
        GetTierCompletionCounts(sectors, db, tier, out int completedCount, out int totalCount);
        if (totalCount <= 0) return 0f;
        return (float)completedCount / totalCount;
    }

    public static bool IsTierCompletedForUnlock(
        IList<SectorTargetSO> sectors,
        IReadOnlyDictionary<string, SectorProgressSaveData> db,
        int tier)
    {
        GetTierCompletionCounts(sectors, db, tier, out int completedCount, out int totalCount);
        if (totalCount <= 0) return false;
        // Esatto confronto >= 80% (4/5) senza errori di arrotondamento float
        return completedCount * 5 >= totalCount * 4;
    }

    public static bool IsTierUnlocked(
        IList<SectorTargetSO> sectors,
        IReadOnlyDictionary<string, SectorProgressSaveData> db,
        int tier,
        int maxConfiguredTiers = DEFAULT_MAX_TIERS)
    {
        int cap = Mathf.Max(1, maxConfiguredTiers);
        if (tier < 1 || tier > cap) return false;
        if (!IsTierPopulated(sectors, tier)) return false;
        if (tier == 1) return true;

        for (int t = 1; t < tier; t++)
        {
            if (!IsTierPopulated(sectors, t) || !IsTierCompletedForUnlock(sectors, db, t))
            {
                return false;
            }
        }
        return true;
    }

    public static bool CanNavigateToTier(
        IList<SectorTargetSO> sectors,
        IReadOnlyDictionary<string, SectorProgressSaveData> db,
        int targetTier,
        int maxConfiguredTiers = DEFAULT_MAX_TIERS)
    {
        return IsTierUnlocked(sectors, db, targetTier, maxConfiguredTiers);
    }

    public static int GetHighestUnlockedPopulatedTier(
        IList<SectorTargetSO> sectors,
        IReadOnlyDictionary<string, SectorProgressSaveData> db,
        int maxConfiguredTiers = DEFAULT_MAX_TIERS)
    {
        int cap = Mathf.Max(1, maxConfiguredTiers);
        int highest = 0;
        for (int t = 1; t <= cap; t++)
        {
            if (IsTierUnlocked(sectors, db, t, cap))
            {
                highest = t;
            }
            else if (t > 1)
            {
                break;
            }
        }
        return highest > 0 ? highest : 1;
    }

    public void LaunchDrone(int slotIndex, SectorTargetSO target)
    {
        if (GameManager.Instance == null || target == null) return;
        if (slotIndex < 0 || slotIndex >= unlockedSlots) return;
        if (activeDrones != null && activeDrones.Exists(d => d != null && d.slotIndex == slotIndex)) return;
        
        BigDouble baseCost = BigDouble.Parse(target.fixedEnergyCost);

        // --- APPLICAZIONE BONUS TEORIA: Sconto specifico per le Sonde (Modello Asintotico) ---
        double discountBonus = GetTheoryBonus(TheoryBonusType.DroneCostDiscount);
        BigDouble finalCost = discountBonus > 0 ? (baseCost / (1.0 + discountBonus)) : baseCost;
        if (finalCost < 0) finalCost = 0;

        // --- MASTER BALANCING SCALAR ---
        if (GameManager.Instance.globalProbeCostMultiplier > 0)
        {
            finalCost *= GameManager.Instance.globalProbeCostMultiplier;
        }
        
        if (!GameManager.Instance.TrySpend(finalCost)) return;

        // --- CONDIZIONE METEO DI SETTORE PRE-LANCIO (Rotazione Deterministica UTC) ---
        SectorConditionSO condition = SectorConditionManager.Instance != null 
            ? SectorConditionManager.Instance.GetActiveCondition(target.id) 
            : null;

        float condDurMult = condition != null ? Mathf.Max(0.1f, condition.durationMultiplier) : 1.0f;
        float condIriMult = condition != null ? Mathf.Max(0f, condition.iridiumMultiplier) : 1.0f;
        float condScanMult = condition != null ? Mathf.Max(0.1f, condition.scanProgressMultiplier) : 1.0f;

        // La durata iniziale riflette la condizione attiva al momento del lancio, il modificatore della Baia Logistica, l'eventuale Wormhole, la teoria Durata Sonde (snapshot al lancio) e lo scalare globale
        float stationDurMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetProbeDurationMultiplier() : 1.0f;
        float wormholeMult = GetWormholeDurationMultiplier(target);
        float globalDurMult = GameManager.Instance.GetEffectiveProbeDurationMultiplier();
        float theoryDurMult = GetProbeDurationTheoryMultiplier();
        float flightDuration = Mathf.Max(1f, target.durationSeconds * condDurMult * stationDurMult * wormholeMult * globalDurMult * theoryDurMult);
        string assignedEventId = "";

        // --- CALCOLO EVENTO CASUALE DI VOLO (Probabilità base 30%) ---
        if (availableFlightEvents != null && availableFlightEvents.Count > 0 && UnityEngine.Random.value <= 0.30f)
        {
            ProbeFlightEventSO chosenEvent = RollRandomFlightEvent();
            if (chosenEvent != null)
            {
                assignedEventId = chosenEvent.eventId;
                flightDuration = Mathf.Max(1f, flightDuration * chosenEvent.durationMultiplier);
            }
        }

        DateTime now = DateTime.UtcNow;
        DateTime rTime = now.AddSeconds(flightDuration);

        ActiveDrone newDrone = new ActiveDrone
        {
            slotIndex = slotIndex,
            targetData = target,
            launchTime = now, 
            returnTime = rTime,
            isCompleted = false,
            activeEventId = assignedEventId,
            launchConditionId = condition != null ? condition.conditionId : "",
            conditionIridiumMultiplier = condIriMult,
            conditionScanMultiplier = condScanMult,
            theoryDurationMultiplier = theoryDurMult,
            missionType = DroneMissionType.Exploration,
            isLanding = false,
            hasTriggeredLaunchVFX = true
        };
        activeDrones.Add(newDrone);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RecordProbeSent(1);
        }

        SpawnVisualDroneLaunch(slotIndex);
        GameManager.Instance.SaveGame();
    }

    public bool CanLaunchColonizationDrone(SectorTargetSO target, out string reason)
    {
        reason = "";
        if (target == null)
        {
            reason = "Settore non valido.";
            return false;
        }

        if (!sectorDatabase.TryGetValue(target.id, out SectorProgressSaveData progress) || !progress.isCompleted)
        {
            reason = "Il settore deve essere prima scansionato al 100%.";
            return false;
        }

        if (progress.isColonized)
        {
            reason = "Questo settore è già una Colonia fondata al 100%.";
            return false;
        }

        if (GetFirstFreeSlotIndex() == -1)
        {
            reason = "Nessuna baia di lancio disponibile nell'Hangar.";
            return false;
        }

        BigDouble energyCost = target.GetColonizationEnergyCost();
        if (GameManager.Instance != null && GameManager.Instance.CurrentEnergy < energyCost)
        {
            reason = $"Energia insufficiente ({FormatNumber(energyCost)} richiesta).";
            return false;
        }

        int iridiumCost = target.GetColonizationIridiumCost();
        if (GameManager.Instance != null && iridiumCost > 0)
        {
            if (GameManager.Instance.PureIridium < iridiumCost)
            {
                reason = $"Iridio insufficiente ({iridiumCost} richiesto).";
                return false;
            }
        }

        return true;
    }

    public void LaunchColonizationDrone(int slotIndex, SectorTargetSO target)
    {
        if (GameManager.Instance == null || target == null) return;
        if (!CanLaunchColonizationDrone(target, out _)) return;

        BigDouble energyCost = target.GetColonizationEnergyCost();
        int iridiumCost = target.GetColonizationIridiumCost();

        if (!GameManager.Instance.TrySpend(energyCost)) return;
        if (iridiumCost > 0)
        {
            if (!GameManager.Instance.TrySpendPureIridium(iridiumCost))
            {
                GameManager.Instance.AddEnergy(energyCost);
                return;
            }
        }

        SectorConditionSO condition = SectorConditionManager.Instance != null 
            ? SectorConditionManager.Instance.GetActiveCondition(target.id) 
            : null;

        float condDurMult = condition != null ? Mathf.Max(0.1f, condition.durationMultiplier) : 1.0f;
        float condIriMult = condition != null ? Mathf.Max(0f, condition.iridiumMultiplier) : 1.0f;
        float condScanMult = condition != null ? Mathf.Max(0.1f, condition.scanProgressMultiplier) : 1.0f;

        float stationDurMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetProbeDurationMultiplier() : 1.0f;
        float wormholeMult = GetWormholeDurationMultiplier(target);
        float globalDurMult = GameManager.Instance.GetEffectiveProbeDurationMultiplier();
        float theoryDurMult = GetProbeDurationTheoryMultiplier();
        float flightDuration = Mathf.Max(1f, target.durationSeconds * condDurMult * stationDurMult * wormholeMult * globalDurMult * theoryDurMult);
        string assignedEventId = "";

        if (availableFlightEvents != null && availableFlightEvents.Count > 0 && UnityEngine.Random.value <= 0.30f)
        {
            ProbeFlightEventSO chosenEvent = RollRandomFlightEvent();
            if (chosenEvent != null)
            {
                assignedEventId = chosenEvent.eventId;
                flightDuration = Mathf.Max(1f, flightDuration * chosenEvent.durationMultiplier);
            }
        }

        DateTime now = DateTime.UtcNow;
        DateTime rTime = now.AddSeconds(flightDuration);

        ActiveDrone newDrone = new ActiveDrone
        {
            slotIndex = slotIndex,
            targetData = target,
            launchTime = now, 
            returnTime = rTime,
            isCompleted = false,
            activeEventId = assignedEventId,
            launchConditionId = condition != null ? condition.conditionId : "",
            conditionIridiumMultiplier = condIriMult,
            conditionScanMultiplier = condScanMult,
            theoryDurationMultiplier = theoryDurMult,
            missionType = DroneMissionType.Colonization,
            isLanding = false,
            hasTriggeredLaunchVFX = true
        };
        activeDrones.Add(newDrone);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RecordProbeSent(1);
        }

        SpawnVisualDroneLaunch(slotIndex);
        GameManager.Instance.SaveGame();
    }

    public bool CanLaunchResearchDrone(SectorTargetSO target, out string reason)
    {
        reason = "";
        if (target == null)
        {
            reason = "Settore non valido.";
            return false;
        }

        if (!sectorDatabase.TryGetValue(target.id, out SectorProgressSaveData progress) || !progress.isColonized)
        {
            reason = "Il settore deve essere prima colonizzato al 100%.";
            return false;
        }

        if (AreAllTheoriesMaxed(target))
        {
            reason = "TEORIE COMPLETATE";
            return false;
        }

        if (GetFirstFreeSlotIndex() == -1)
        {
            reason = "NESSUNA SONDA IN BAIA";
            return false;
        }

        BigDouble baseCost = BigDouble.Parse(target.fixedEnergyCost);
        double discountBonus = GetTheoryBonus(TheoryBonusType.DroneCostDiscount);
        BigDouble finalCost = discountBonus > 0 ? (baseCost / (1.0 + discountBonus)) : baseCost;
        if (finalCost < 0) finalCost = 0;
        if (GameManager.Instance != null && GameManager.Instance.globalProbeCostMultiplier > 0)
        {
            finalCost *= GameManager.Instance.globalProbeCostMultiplier;
        }

        if (GameManager.Instance != null && GameManager.Instance.CurrentEnergy < finalCost)
        {
            reason = "ENERGIA INSUFFICIENTE";
            return false;
        }

        return true;
    }

    public void LaunchResearchDrone(int slotIndex, SectorTargetSO target)
    {
        if (GameManager.Instance == null || target == null) return;
        if (!CanLaunchResearchDrone(target, out _)) return;

        BigDouble baseCost = BigDouble.Parse(target.fixedEnergyCost);
        double discountBonus = GetTheoryBonus(TheoryBonusType.DroneCostDiscount);
        BigDouble finalCost = discountBonus > 0 ? (baseCost / (1.0 + discountBonus)) : baseCost;
        if (finalCost < 0) finalCost = 0;
        if (GameManager.Instance != null && GameManager.Instance.globalProbeCostMultiplier > 0)
        {
            finalCost *= GameManager.Instance.globalProbeCostMultiplier;
        }

        if (!GameManager.Instance.TrySpend(finalCost)) return;

        SectorConditionSO condition = SectorConditionManager.Instance != null 
            ? SectorConditionManager.Instance.GetActiveCondition(target.id) 
            : null;

        float condDurMult = condition != null ? Mathf.Max(0.1f, condition.durationMultiplier) : 1.0f;
        float condIriMult = condition != null ? Mathf.Max(0f, condition.iridiumMultiplier) : 1.0f;
        float condScanMult = condition != null ? Mathf.Max(0.1f, condition.scanProgressMultiplier) : 1.0f;

        float stationDurMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetProbeDurationMultiplier() : 1.0f;
        float wormholeMult = GetWormholeDurationMultiplier(target);
        float globalDurMult = (GameManager.Instance != null)
            ? GameManager.Instance.GetEffectiveProbeDurationMultiplier()
            : 1.0f;
        float theoryDurMult = GetProbeDurationTheoryMultiplier();
        float flightDuration = Mathf.Max(1f, target.durationSeconds * condDurMult * stationDurMult * wormholeMult * globalDurMult * theoryDurMult);
        string assignedEventId = "";

        // --- CALCOLO EVENTO CASUALE DI VOLO (Probabilità base 30%) ---
        if (availableFlightEvents != null && availableFlightEvents.Count > 0 && UnityEngine.Random.value <= 0.30f)
        {
            ProbeFlightEventSO chosenEvent = RollRandomFlightEvent();
            if (chosenEvent != null)
            {
                assignedEventId = chosenEvent.eventId;
                flightDuration = Mathf.Max(1f, flightDuration * chosenEvent.durationMultiplier);
            }
        }

        DateTime now = DateTime.UtcNow;
        DateTime rTime = now.AddSeconds(flightDuration);

        ActiveDrone newDrone = new ActiveDrone
        {
            slotIndex = slotIndex,
            targetData = target,
            launchTime = now,
            returnTime = rTime,
            isCompleted = false,
            activeEventId = assignedEventId,
            launchConditionId = condition != null ? condition.conditionId : "",
            conditionIridiumMultiplier = condIriMult,
            conditionScanMultiplier = condScanMult,
            theoryDurationMultiplier = theoryDurMult,
            missionType = DroneMissionType.Research,
            isLanding = false,
            hasTriggeredLaunchVFX = true
        };
        activeDrones.Add(newDrone);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RecordProbeSent(1);
        }

        SpawnVisualDroneLaunch(slotIndex);
        GameManager.Instance.SaveGame();
    }

    public struct DroneTripResult
    {
        public int slotIndex;
        public string logText;
        public BigDouble energyGained;
        public int iridiumGained;
        public Dictionary<PhysicalTheorySO, int> rewardedTheories;
        public StoryChapterSO unlockedChapter;
        public ProbeFlightEventSO flightEvent;
        public DroneMissionType missionType;
        public bool sectorBecameColonized;
        public int currentColonizationProbes;
        public int requiredColonizationProbes;
    }

    public void ClaimDrone(int slotIndex, Action<DroneTripResult> onResultCallback = null)
    {
        ActiveDrone drone = activeDrones.Find(d => d.slotIndex == slotIndex);
        if (drone != null)
        {
            ClaimDrone(drone, onResultCallback);
        }
    }

    public void ClaimDrone(int slotIndex, Action<string, Dictionary<PhysicalTheorySO, int>> onLogReadyCallback)
    {
        ClaimDrone(slotIndex, (result) => 
        {
            onLogReadyCallback?.Invoke(result.logText, result.rewardedTheories);
        });
    }

    public void ClaimDrone(ActiveDrone drone, Action<string, Dictionary<PhysicalTheorySO, int>> onLogReadyCallback)
    {
        ClaimDrone(drone, (result) => 
        {
            onLogReadyCallback?.Invoke(result.logText, result.rewardedTheories);
        });
    }

    public void ClaimDrone(ActiveDrone drone, Action<DroneTripResult> onResultCallback = null)
    {
        if (!PrepareDroneClaim(drone, out DroneTripResult result)) return;
        CommitDroneClaim(drone);
        onResultCallback?.Invoke(result);
    }

    /// <summary>
    /// Prepara e memorizza il risultato della missione (senza ancora accreditare risorse, teorie o avanzamenti).
    /// Se già calcolato in precedenza per questa sonda, restituisce il risultato in cache evitando nuovi roll casuali.
    /// </summary>
    public bool PrepareDroneClaim(ActiveDrone drone, out DroneTripResult result)
    {
        result = default;
        if (drone == null || !drone.isCompleted || drone.targetData == null) return false;

        if (drone.hasPendingResult)
        {
            result = drone.pendingResult;
            return true;
        }

        int slotIdx = drone.slotIndex;
        SectorTargetSO target = drone.targetData;
        ProbeFlightEventSO flightEvent = !string.IsNullOrEmpty(drone.activeEventId) ? GetEventById(drone.activeEventId) : null;
        SectorConditionSO launchCondition = SectorConditionManager.Instance != null && !string.IsNullOrEmpty(drone.launchConditionId)
            ? SectorConditionManager.Instance.GetConditionById(drone.launchConditionId)
            : null;

        sectorDatabase.TryGetValue(target.id, out SectorProgressSaveData existingProgress);

        // --- GESTIONE MISSIONE DI COLONIZZAZIONE ---
        if (drone.missionType == DroneMissionType.Colonization)
        {
            int nextColonizationProbes = (existingProgress != null ? existingProgress.currentColonizationProbes : 0) + 1;
            int req = target.GetEffectiveRequiredColonizationProbes();
            bool wasColonized = existingProgress != null && existingProgress.isColonized;
            bool wasWormholeOpen = existingProgress != null && existingProgress.isWormholeOpen;

            bool wormholeJustOpened = false;
            if (target.celestialType == SectorCelestialType.RemoteStar)
            {
                float dysonProgress = Mathf.Clamp01((float)nextColonizationProbes / req) * 100f;
                if (dysonProgress >= 100f && !wasWormholeOpen)
                {
                    wormholeJustOpened = true;
                }
            }

            bool newlyColonized = nextColonizationProbes >= req && !wasColonized;

            string colLog;
            if (wormholeJustOpened)
            {
                colLog = $"★ SFERA DI DYSON COMPLETATA (100%) ★\nL'energia della stella {target.targetName} ha stabilizzato un VARCO SPAZIOTEMPORALE permanente! Tutte le rotte interstellari remote viaggiano ora a velocità quadruplicata (-75% durata).";
            }
            else if (newlyColonized)
            {
                colLog = $"Colonia insediata con successo su {target.targetName}! La colonia è ora pienamente efficiente e invierà spedizioni periodiche di Iridio alla stazione spaziale.";
            }
            else
            {
                colLog = $"Modulo di colonizzazione depositato con successo su {target.targetName} ({nextColonizationProbes}/{req}).";
            }

            result = new DroneTripResult
            {
                slotIndex = slotIdx,
                logText = colLog,
                energyGained = 0,
                iridiumGained = 0,
                rewardedTheories = new Dictionary<PhysicalTheorySO, int>(),
                unlockedChapter = null,
                flightEvent = flightEvent,
                missionType = DroneMissionType.Colonization,
                sectorBecameColonized = newlyColonized,
                currentColonizationProbes = nextColonizationProbes,
                requiredColonizationProbes = req
            };

            drone.pendingScanSteps = 0;
            drone.pendingResult = result;
            drone.hasPendingResult = true;
            return true;
        }

        // --- GESTIONE MISSIONE DI RICERCA SCIENTIFICA ---
        if (drone.missionType == DroneMissionType.Research)
        {
            Dictionary<PhysicalTheorySO, int> researchTheories = RollTheoryDrops(target);

            result = new DroneTripResult
            {
                slotIndex = slotIdx,
                logText = GenerateMinimalMissionLog(target, flightEvent, launchCondition),
                energyGained = 0,
                iridiumGained = 0,
                rewardedTheories = researchTheories,
                unlockedChapter = null,
                flightEvent = flightEvent,
                missionType = DroneMissionType.Research,
                sectorBecameColonized = false,
                currentColonizationProbes = existingProgress != null ? existingProgress.currentColonizationProbes : 0,
                requiredColonizationProbes = target.GetEffectiveRequiredColonizationProbes()
            };

            drone.pendingScanSteps = 0;
            drone.pendingResult = result;
            drone.hasPendingResult = true;
            return true;
        }

        // --- GESTIONE MISSIONE DI ESPLORAZIONE ---
        int baseScanSteps = Mathf.Max(1, Mathf.RoundToInt(1.0f * drone.conditionScanMultiplier));
        int bonusSteps = (flightEvent != null) ? Mathf.Max(0, flightEvent.bonusScanSteps) : 0;
        int totalScansToAdd = baseScanSteps + bonusSteps;
        int nextScans = (existingProgress != null ? existingProgress.currentScans : 0) + totalScansToAdd;
        bool alreadyCompleted = existingProgress != null && existingProgress.isCompleted;

        StoryChapterSO unlockedChapter = null;
        if (!alreadyCompleted && nextScans >= target.requiredScans && target.unlockedStoryChapter != null)
        {
            unlockedChapter = target.unlockedStoryChapter;
        }

        Dictionary<PhysicalTheorySO, int> rewardedTheories = RollTheoryDrops(target);

        int iridiumGained = 0;
        int minIri = Mathf.Min(target.minIridiumPerScan, target.maxIridiumPerScan);
        int maxIri = Mathf.Max(target.minIridiumPerScan, target.maxIridiumPerScan);
        if (maxIri > 0)
        {
            int baseIri = UnityEngine.Random.Range(minIri, maxIri + 1);
            float condMultiplier = drone.conditionIridiumMultiplier > 0f ? drone.conditionIridiumMultiplier : 1.0f;
            float eventMultiplier = (flightEvent != null) ? Mathf.Max(0f, flightEvent.iridiumMultiplier) : 1.0f;
            float totalMultiplier = condMultiplier * eventMultiplier;

            if (StationBonuses.Instance != null)
            {
                totalMultiplier *= StationBonuses.Instance.GetVaultIridiumMultiplier();
            }
            if (GameManager.Instance != null && GameManager.Instance.globalIridiumYieldMultiplier > 0)
            {
                totalMultiplier *= GameManager.Instance.globalIridiumYieldMultiplier;
            }
            totalMultiplier *= GetProbeRewardTheoryMultiplier();

            iridiumGained = Mathf.RoundToInt(baseIri * totalMultiplier);
            if (baseIri > 0 && totalMultiplier > 0f && iridiumGained == 0) iridiumGained = 1;
        }

        BigDouble energyGained = 0;
        if (target.celestialType == SectorCelestialType.Singularity)
        {
            float dilatedHours = target.GetTimeDilationSimulatedHours();
            BigDouble incomePerSec = GameManager.Instance != null ? GameManager.Instance.EffectiveStableIncomePerSec : 0;
            if (incomePerSec <= 0 && GameManager.Instance != null) incomePerSec = GameManager.Instance.RawPassiveProduction;
            if (incomePerSec <= 0) incomePerSec = 100;

            energyGained = incomePerSec * (dilatedHours * 3600.0);
        }

        result = new DroneTripResult
        {
            slotIndex = slotIdx,
            logText = GenerateMinimalMissionLog(target, flightEvent, launchCondition),
            energyGained = energyGained,
            iridiumGained = iridiumGained,
            rewardedTheories = rewardedTheories,
            unlockedChapter = unlockedChapter,
            flightEvent = flightEvent,
            missionType = DroneMissionType.Exploration,
            sectorBecameColonized = false,
            currentColonizationProbes = existingProgress != null ? existingProgress.currentColonizationProbes : 0,
            requiredColonizationProbes = target.GetEffectiveRequiredColonizationProbes()
        };

        drone.pendingScanSteps = totalScansToAdd;
        drone.pendingResult = result;
        drone.hasPendingResult = true;
        return true;
    }

    /// <summary>
    /// Accredita sul conto del giocatore tutte le ricompense preparate per la sonda e libera lo slot.
    /// </summary>
    public void CommitDroneClaim(ActiveDrone drone)
    {
        if (drone == null || !drone.isCompleted || drone.targetData == null) return;
        if (!drone.hasPendingResult && !PrepareDroneClaim(drone, out _)) return;

        DroneTripResult result = drone.pendingResult;
        int slotIdx = drone.slotIndex;
        SectorTargetSO target = drone.targetData;

        if (!sectorDatabase.TryGetValue(target.id, out SectorProgressSaveData progress))
        {
            progress = new SectorProgressSaveData
            {
                sectorId = target.id,
                currentScans = 0,
                isCompleted = false
            };
            sectorDatabase[target.id] = progress;
        }

        if (drone.missionType == DroneMissionType.Colonization)
        {
            progress.currentColonizationProbes++;
            int req = target.GetEffectiveRequiredColonizationProbes();

            if (target.celestialType == SectorCelestialType.RemoteStar)
            {
                progress.dysonSphereProgress = Mathf.Clamp01((float)progress.currentColonizationProbes / req) * 100f;
                if (progress.dysonSphereProgress >= 100f && !progress.isWormholeOpen)
                {
                    progress.isWormholeOpen = true;
                    OnWormholeOpened?.Invoke(target);
                }
            }

            if (progress.currentColonizationProbes >= req && !progress.isColonized)
            {
                progress.isColonized = true;
                progress.colonyShipmentTimer = 0f;
                progress.lastEnergyUpdateTimestampUTC = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                OnSectorColonized?.Invoke(target);
                if (GameManager.Instance != null) GameManager.Instance.NotifyStatisticsUpdated();
            }
        }
        else if (drone.missionType == DroneMissionType.Research)
        {
            CreditTheoryDrops(result.rewardedTheories, slotIdx);
        }
        else
        {
            progress.currentScans += Mathf.Max(1, drone.pendingScanSteps);
            if (progress.currentScans >= target.requiredScans && !progress.isCompleted)
            {
                progress.isCompleted = true;
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.NotifyStatisticsUpdated();
                }
            }

            CreditTheoryDrops(result.rewardedTheories, slotIdx);

            if (result.iridiumGained > 0 && GameManager.Instance != null)
            {
                GameManager.Instance.AddPureIridium(result.iridiumGained);
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ShowPureIridiumFeedback(result.iridiumGained);
                }
            }

            if (result.energyGained > 0 && GameManager.Instance != null)
            {
                GameManager.Instance.AddEnergy(result.energyGained);
            }
        }

        drone.activeEventId = "";
        drone.launchConditionId = "";
        drone.hasPendingResult = false;
        drone.pendingScanSteps = 0;
        activeDrones.Remove(drone);
        if (GameManager.Instance != null) GameManager.Instance.SaveGame();
        DismissDroneArrivalNotification(slotIdx);
        OnSectorProgressUpdated?.Invoke(target.id);
    }

    private Dictionary<PhysicalTheorySO, int> RollTheoryDrops(SectorTargetSO target)
    {
        Dictionary<PhysicalTheorySO, int> drops = new Dictionary<PhysicalTheorySO, int>();
        if (target == null || target.theoryPool == null || target.theoryPool.Count == 0) return drops;

        int minD = Mathf.Min(target.minDataDrops, target.maxDataDrops);
        int maxD = Mathf.Max(target.minDataDrops, target.maxDataDrops);
        int baseDataSlots = UnityEngine.Random.Range(minD, maxD + 1);
        double scaledDataSlots = baseDataSlots * (double)GetProbeRewardTheoryMultiplier();
        int totalDataSlots = (int)Math.Floor(scaledDataSlots);
        double fractionalSlot = scaledDataSlots - totalDataSlots;
        if (fractionalSlot > 0.0 && UnityEngine.Random.value < (float)fractionalSlot)
        {
            totalDataSlots++;
        }

        int totalWeight = 0;
        for (int i = 0; i < target.theoryPool.Count; i++)
        {
            var item = target.theoryPool[i];
            if (item != null && item.theory != null && item.dropWeight > 0)
            {
                totalWeight += item.dropWeight;
            }
        }

        if (totalWeight <= 0 || totalDataSlots <= 0) return drops;

        for (int slot = 0; slot < totalDataSlots; slot++)
        {
            int roll = UnityEngine.Random.Range(0, totalWeight);
            int cumulative = 0;
            PhysicalTheorySO pickedTheory = null;

            for (int i = 0; i < target.theoryPool.Count; i++)
            {
                var item = target.theoryPool[i];
                if (item != null && item.theory != null && item.dropWeight > 0)
                {
                    cumulative += item.dropWeight;
                    if (roll < cumulative)
                    {
                        pickedTheory = item.theory;
                        break;
                    }
                }
            }

            if (pickedTheory != null)
            {
                if (drops.ContainsKey(pickedTheory)) drops[pickedTheory] += 1;
                else drops[pickedTheory] = 1;
            }
        }

        return drops;
    }

    private void CreditTheoryDrops(Dictionary<PhysicalTheorySO, int> rewardedTheories, int slotIndex = -1)
    {
        if (rewardedTheories == null || rewardedTheories.Count == 0) return;

        int totalDataCredited = 0;
        List<TheoryRarity> packetRarities = new List<TheoryRarity>();
        foreach (var kvp in rewardedTheories)
        {
            PhysicalTheorySO theory = kvp.Key;
            int amount = kvp.Value;
            if (theory == null || amount <= 0) continue;

            if (!theoryDatabase.TryGetValue(theory.id, out RuntimeTheory tState))
            {
                tState = new RuntimeTheory { level = 0, accumulatedData = 0 };
                theoryDatabase[theory.id] = tState;
            }

            tState.accumulatedData += amount;
            totalDataCredited += amount;
            for (int k = 0; k < amount; k++)
            {
                packetRarities.Add(theory.rarity);
            }
            CheckTheoryDevelopmentNotification(theory);
        }

        if (totalDataCredited > 0)
        {
            OnTheoryDataTransfer?.Invoke(slotIndex, packetRarities);
            OnTheoryDataReceived?.Invoke(totalDataCredited);
        }
    }

    private void SpawnVisualDroneLaunch(int slotIndex = -1)
    {
        if (droneLaunchPrefab == null) return;
        Vector3 startPos;
        Vector3 startDir;
        Vector3 driftVelocity = Vector3.zero;

        bool invertLaunch = (directionMode == DockDirectionMode.Bidirezionale_Casuale)
            ? (UnityEngine.Random.value > 0.5f)
            : ((directionMode == DockDirectionMode.Solo_Down_Y) || invertDirection);

        Transform pad = null;
        if (OrbitalDockManager.Instance != null && OrbitalDockManager.Instance.HasActiveDock)
        {
            pad = OrbitalDockManager.Instance.GetPadForSlot(slotIndex);
            if (pad != null)
            {
                driftVelocity = OrbitalDockManager.Instance.GetPadDriftVelocity(pad);
            }
        }
        else
        {
            SpaceportHub spaceport = UnityEngine.Object.FindFirstObjectByType<SpaceportHub>();
            if (spaceport != null)
            {
                pad = spaceport.GetRandomPad();
                if (pad != null)
                {
                    driftVelocity = spaceport.GetPadDriftVelocity(pad);
                }
            }
        }

        if (pad != null)
        {
            startPos = pad.position;
            startDir = SpaceshipLanding.GetAxisDirection(pad, dockAxis, invertLaunch);

            if (OrbitalDockManager.Instance != null)
            {
                OrbitalDockManager.Instance.NotifyPadLaunch(pad, 2.4f);
            }
        }
        else
        {
            if (Camera.main == null) return;
            startPos = (Camera.main.transform.position + Camera.main.transform.forward * 10f).normalized * 1.6f; 
            startDir = invertLaunch ? -startPos.normalized : startPos.normalized;
        }

        var drone = Instantiate(droneLaunchPrefab);
        drone.transform.localScale = Vector3.one * droneScale;
        drone.Launch(startPos, startDir, driftVelocity);
    }

    private void SpawnVisualDroneLanding(ActiveDrone drone, Action onLandedCallback)
    {
        if (droneLandingPrefab == null) { onLandedCallback?.Invoke(); return; }

        int slotIdx = drone != null ? drone.slotIndex : -1;
        Transform pad = null;
        if (OrbitalDockManager.Instance != null && OrbitalDockManager.Instance.HasActiveDock)
        {
            pad = OrbitalDockManager.Instance.GetPadForSlot(slotIdx);
        }
        else
        {
            SpaceportHub spaceport = UnityEngine.Object.FindFirstObjectByType<SpaceportHub>();
            pad = spaceport != null ? spaceport.GetRandomPad() : null;
        }

        bool invertLanding = (directionMode == DockDirectionMode.Bidirezionale_Casuale)
            ? (UnityEngine.Random.value > 0.5f)
            : ((directionMode == DockDirectionMode.Solo_Down_Y) || invertDirection);

        var visualDrone = Instantiate(droneLandingPrefab);
        visualDrone.transform.localScale = Vector3.one * droneScale;
        visualDrone.dockAxis = dockAxis;
        visualDrone.directionMode = directionMode;
        visualDrone.invertDirection = invertLanding;

        if (pad != null)
        {
            if (OrbitalDockManager.Instance != null)
            {
                OrbitalDockManager.Instance.NotifyPadLanding(pad, Mathf.Max(1.0f, visualDrone.duration));
            }
            visualDrone.BeginLanding(pad, (pos) => { onLandedCallback?.Invoke(); });
        }
        else
        {
            if (Camera.main == null) { onLandedCallback?.Invoke(); return; }
            Vector3 landPos = (Camera.main.transform.position + Camera.main.transform.forward * 10f).normalized * 1.6f;
            Vector3 spacePos = Camera.main.transform.position + (Camera.main.transform.up * 8f) - (Camera.main.transform.forward * 2f);
            visualDrone.BeginLanding(spacePos, landPos, (pos) => { onLandedCallback?.Invoke(); });
        }
    }

    private void SpawnVisualDroneLanding(Action onLandedCallback)
    {
        SpawnVisualDroneLanding(null, onLandedCallback);
    }

    private string GenerateMinimalMissionLog(
        SectorTargetSO target,
        ProbeFlightEventSO flightEvent = null,
        SectorConditionSO launchCondition = null)
    {
        if (target == null) return string.Empty;

        StringBuilder sb = new StringBuilder();
        sb.Append($"<color=#FFFFFF>> DESTINAZIONE:</color> <b>{target.targetName.ToUpper()}</b>");

        if (launchCondition != null)
        {
            sb.Append($"\n<color=#00E5FF>> METEO:</color> <color=#{ColorUtility.ToHtmlStringRGB(launchCondition.statusColor)}><b>{launchCondition.conditionName.ToUpper()}</b></color>");
        }

        if (flightEvent != null)
        {
            string impactString = FormatEventImpact(flightEvent);
            bool hasImpact = !string.IsNullOrEmpty(impactString) && impactString != "Nessuna variazione metrica rilevata";
            if (hasImpact)
            {
                sb.Append($"\n<color=#FFAA00>> EVENTO: <b>{flightEvent.eventTitle.ToUpper()}</b></color> <color=#00FFFF>({impactString})</color>");
            }
            else
            {
                sb.Append($"\n<color=#FFAA00>> EVENTO: <b>{flightEvent.eventTitle.ToUpper()}</b></color>");
            }
        }

        return sb.ToString();
    }

    private string FormatEventImpact(ProbeFlightEventSO ev)
    {
        if (ev == null) return string.Empty;

        List<string> details = new List<string>();

        if (Mathf.Abs(ev.durationMultiplier - 1.0f) > 0.001f)
        {
            int durDelta = Mathf.RoundToInt((ev.durationMultiplier - 1.0f) * 100f);
            details.Add($"Durata: {(durDelta > 0 ? "+" : "")}{durDelta}%");
        }

        if (Mathf.Abs(ev.iridiumMultiplier - 1.0f) > 0.001f)
        {
            int iriDelta = Mathf.RoundToInt((ev.iridiumMultiplier - 1.0f) * 100f);
            details.Add($"Iridio: {(iriDelta > 0 ? "+" : "")}{iriDelta}%");
        }

        if (ev.bonusScanSteps > 0)
        {
            details.Add($"Scansione: +{ev.bonusScanSteps} {(ev.bonusScanSteps == 1 ? "scansione" : "scansioni")}");
        }

        return details.Count > 0 ? string.Join(" | ", details) : "Nessuna variazione metrica rilevata";
    }
    
    private void EnsureTheoryLookup()
    {
        if (allTheories == null || allTheories.Count == 0)
        {
            PhysicalTheorySO[] loadedTheories = Resources.LoadAll<PhysicalTheorySO>("Physical_Theory");
            if (loadedTheories != null && loadedTheories.Length > 0)
            {
                allTheories = new List<PhysicalTheorySO>(loadedTheories);
            }
        }

        int count = allTheories != null ? allTheories.Count : 0;
        if (ReferenceEquals(_theoryLookupSourceList, allTheories) && _theoryLookupBuiltCount == count && (_theoryByIdLookup.Count > 0 || count == 0)) return;
        _theoryLookupSourceList = allTheories;
        _theoryLookupBuiltCount = count;
        _theoryByIdLookup.Clear();
        if (allTheories == null) return;
        for (int i = 0; i < allTheories.Count; i++)
        {
            var t = allTheories[i];
            if (t != null && !string.IsNullOrEmpty(t.id))
            {
                _theoryByIdLookup[t.id] = t;
            }
        }
    }

    public PhysicalTheorySO GetTheoryDefinition(string theoryId)
    {
        if (string.IsNullOrEmpty(theoryId)) return null;
        EnsureTheoryLookup();
        if (_theoryByIdLookup.TryGetValue(theoryId, out PhysicalTheorySO theory))
        {
            return theory;
        }
        if (allTheories != null)
        {
            for (int i = 0; i < allTheories.Count; i++)
            {
                var candidate = allTheories[i];
                if (candidate != null && candidate.id == theoryId)
                {
                    _theoryByIdLookup[theoryId] = candidate;
                    return candidate;
                }
            }
        }
        return null;
    }

    public int GetMaxActiveTheories()
    {
        int astrolabeLevel = 0;
        if (OrbitalStationManager.ActiveInstance != null)
        {
            astrolabeLevel = OrbitalStationManager.ActiveInstance.GetPieceLevel("mod_astrolabe");
        }
        else
        {
            OrbitalStationManager osm = FindFirstObjectByType<OrbitalStationManager>();
            if (osm != null)
            {
                astrolabeLevel = osm.GetPieceLevel("mod_astrolabe");
            }
        }

        return Mathf.Clamp(astrolabeLevel, BASE_ACTIVE_THEORY_SLOTS, MAX_ACTIVE_THEORY_SLOTS);
    }

    public void SyncMaxActiveTheories()
    {
        int prevMax = maxActiveTheories;
        maxActiveTheories = GetMaxActiveTheories();
        bool sanitizedChanged = SanitizeActiveTheories(maxActiveTheories);
        if (prevMax != maxActiveTheories || sanitizedChanged)
        {
            OnTheoriesVisualStateChanged?.Invoke();
        }
    }

    public void RecalculateUnlockedTheorySlotsOnReset()
    {
        maxActiveTheories = BASE_ACTIVE_THEORY_SLOTS;
        SyncMaxActiveTheories();
    }

    public void ResetAllForHardReset()
    {
        activeDrones.Clear();
        theoryDatabase.Clear();
        activeTheoryIDs.Clear();
        sectorDatabase.Clear();
        unlockedSlots = StationBonuses.Instance != null ? StationBonuses.Instance.GetTotalProbeSlots() : 0;
        maxActiveTheories = BASE_ACTIVE_THEORY_SLOTS;
        DismissAllDroneArrivalNotifications();
    }

    /// <summary>
    /// Accredita dati campione (TB) su una Teoria Base idonea (preferibilmente non ancora teorizzata),
    /// utilizzato come ricompensa dell'obiettivo iniziale sulle Sonde per far testare subito la Matrice Teorie.
    /// </summary>
    public bool GrantSampleTheoryData(int dataAmount)
    {
        if (dataAmount <= 0) return false;
        EnsureTheoryLookup();
        if (allTheories == null || allTheories.Count == 0) return false;

        PhysicalTheorySO candidate = null;
        // 1. Preferisce una teoria Base a livello 0 (mai sviluppata)
        for (int i = 0; i < allTheories.Count; i++)
        {
            var t = allTheories[i];
            if (t == null || string.IsNullOrEmpty(t.id)) continue;
            if (t.rarity != TheoryRarity.Base) continue;
            if (!theoryDatabase.TryGetValue(t.id, out RuntimeTheory st) || st == null || st.level == 0)
            {
                candidate = t;
                break;
            }
        }
        // 2. Fallback: qualsiasi teoria non al livello massimo
        if (candidate == null)
        {
            for (int i = 0; i < allTheories.Count; i++)
            {
                var t = allTheories[i];
                if (t == null || string.IsNullOrEmpty(t.id)) continue;
                int lvl = theoryDatabase.TryGetValue(t.id, out RuntimeTheory st) && st != null ? st.level : 0;
                if (lvl < PhysicalTheorySO.MAX_LEVEL)
                {
                    candidate = t;
                    break;
                }
            }
        }

        if (candidate == null) return false;

        if (!theoryDatabase.TryGetValue(candidate.id, out RuntimeTheory state) || state == null)
        {
            state = new RuntimeTheory { level = 0, accumulatedData = 0 };
            theoryDatabase[candidate.id] = state;
        }

        state.accumulatedData += dataAmount;
        CheckTheoryDevelopmentNotification(candidate);
        OnTheoryDataReceived?.Invoke(dataAmount);
        OnTheoriesVisualStateChanged?.Invoke();

        if (GameManager.Instance != null && GameManager.Instance.IsGameFullyLoaded)
        {
            GameManager.Instance.SaveGame();
        }
        return true;
    }

    public bool HasAnyTheoryDataOrUnlocked()
    {
        if (activeTheoryIDs != null && activeTheoryIDs.Count > 0) return true;
        if (theoryDatabase == null) return false;
        foreach (var kvp in theoryDatabase)
        {
            if (kvp.Value != null && (kvp.Value.level > 0 || kvp.Value.accumulatedData > 0))
            {
                return true;
            }
        }
        return false;
    }

    public bool HasAnyEquippedAndUpgradedTheory()
    {
        if (activeTheoryIDs == null || activeTheoryIDs.Count == 0 || theoryDatabase == null) return false;
        for (int i = 0; i < activeTheoryIDs.Count; i++)
        {
            string id = activeTheoryIDs[i];
            if (!string.IsNullOrEmpty(id)
                && theoryDatabase.TryGetValue(id, out RuntimeTheory state)
                && state != null
                && state.level >= 1)
            {
                return true;
            }
        }
        return false;
    }

    private bool SanitizeActiveTheories(int maxSlots)
    {
        if (activeTheoryIDs == null)
        {
            activeTheoryIDs = new List<string>();
            return false;
        }

        bool changed = false;
        var seen = new HashSet<string>();
        for (int i = activeTheoryIDs.Count - 1; i >= 0; i--)
        {
            string id = activeTheoryIDs[i];
            bool validOwned = !string.IsNullOrEmpty(id)
                && seen.Add(id)
                && theoryDatabase != null
                && theoryDatabase.TryGetValue(id, out RuntimeTheory state)
                && state != null
                && state.level > 0;

            if (!validOwned)
            {
                activeTheoryIDs.RemoveAt(i);
                changed = true;
            }
        }

        if (activeTheoryIDs.Count > maxSlots)
        {
            activeTheoryIDs.RemoveRange(maxSlots, activeTheoryIDs.Count - maxSlots);
            changed = true;
        }

        if (changed && GameManager.Instance != null)
        {
            GameManager.Instance.UpdateCapsFromResearch();
        }
        return changed;
    }

    public bool TryEquipTheory(string theoryId, int dropIndex = -1)
    {
        if (string.IsNullOrEmpty(theoryId)) return false;
        if (!theoryDatabase.TryGetValue(theoryId, out RuntimeTheory state) || state == null || state.level <= 0)
            return false;

        int maxSlots = GetMaxActiveTheories();
        maxActiveTheories = maxSlots;

        if (activeTheoryIDs == null) activeTheoryIDs = new List<string>();

        int existingIdx = activeTheoryIDs.IndexOf(theoryId);
        if (existingIdx >= 0)
        {
            if (dropIndex >= 0 && dropIndex < activeTheoryIDs.Count && dropIndex != existingIdx)
            {
                string displaced = activeTheoryIDs[dropIndex];
                activeTheoryIDs[dropIndex] = theoryId;
                activeTheoryIDs[existingIdx] = displaced;
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.UpdateCapsFromResearch();
                    GameManager.Instance.SaveGame();
                }
                OnTheoriesVisualStateChanged?.Invoke();
                return true;
            }
            return false;
        }

        if (dropIndex >= 0 && dropIndex < activeTheoryIDs.Count && dropIndex < maxSlots)
        {
            activeTheoryIDs[dropIndex] = theoryId;
        }
        else if (activeTheoryIDs.Count < maxSlots)
        {
            activeTheoryIDs.Add(theoryId);
        }
        else
        {
            return false;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.UpdateCapsFromResearch();
            GameManager.Instance.SaveGame();
        }
        OnTheoriesVisualStateChanged?.Invoke();
        return true;
    }

    public bool UnequipTheory(string theoryId)
    {
        if (string.IsNullOrEmpty(theoryId) || activeTheoryIDs == null) return false;
        bool removed = activeTheoryIDs.Remove(theoryId);
        if (removed && GameManager.Instance != null)
        {
            GameManager.Instance.UpdateCapsFromResearch();
            GameManager.Instance.SaveGame();
        }
        if (removed) OnTheoriesVisualStateChanged?.Invoke();
        return removed;
    }

    public float GetProbeDurationTheoryMultiplier()
    {
        double speedBonus = GetTheoryBonus(TheoryBonusType.ProbeDuration);
        return speedBonus > 0.0 ? (float)(1.0 / (1.0 + speedBonus)) : 1.0f;
    }

    public float GetProbeRewardTheoryMultiplier()
    {
        double rewardBonus = GetTheoryBonus(TheoryBonusType.ProbeReward);
        return rewardBonus > 0.0 ? (float)(1.0 + rewardBonus) : 1.0f;
    }

    public double GetTheoryBonus(TheoryBonusType type)
    {
        if (activeTheoryIDs == null || activeTheoryIDs.Count == 0) return 0;
        EnsureTheoryLookup();

        double total = 0;
        for (int i = 0; i < activeTheoryIDs.Count; i++)
        {
            string id = activeTheoryIDs[i];
            if (string.IsNullOrEmpty(id)) continue;
            if (theoryDatabase.TryGetValue(id, out RuntimeTheory state) && _theoryByIdLookup.TryGetValue(id, out PhysicalTheorySO theory))
            {
                if (theory != null && theory.bonusType == type)
                {
                    total += theory.GetBonusAtLevel(state.level);
                }
            }
        }
        return total;
    }

    private string FormatNumber(BigDouble number, int decimals = 2)
    {
        return UIManager.FormatNumber(number, decimals);
    }

    private void OnDrawGizmos()
    {
        SpaceportHub spaceport = UnityEngine.Object.FindFirstObjectByType<SpaceportHub>();
        if (spaceport != null)
        {
            List<Transform> pads = (spaceport.launchPads != null && spaceport.launchPads.Count > 0) 
                ? spaceport.launchPads 
                : new List<Transform> { spaceport.transform };

            foreach (var pad in pads)
            {
                if (pad != null)
                {
                    Vector3 dir = SpaceshipLanding.GetAxisDirection(pad, dockAxis, invertDirection);
                    
                    // Freccia VERDE: Decollo (+Y)
                    Gizmos.color = Color.green;
                    Gizmos.DrawRay(pad.position, dir * 3.5f);
                    Gizmos.DrawWireSphere(pad.position + dir * 3.5f, 0.15f);

                    // Freccia CIANO: Atterraggio (+Y)
                    Gizmos.color = Color.cyan;
                    Gizmos.DrawRay(pad.position + dir * 4f, -dir * 4f);
                    Gizmos.DrawWireSphere(pad.position, 0.2f);

                    // Se Bidirezionale, mostra anche le frecce per -Y (lato opposto)
                    if (directionMode == DockDirectionMode.Bidirezionale_Casuale)
                    {
                        Vector3 dirDown = -dir;

                        // Freccia VERDE CHIARO: Decollo verso -Y
                        Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.7f);
                        Gizmos.DrawRay(pad.position, dirDown * 3.5f);
                        Gizmos.DrawWireSphere(pad.position + dirDown * 3.5f, 0.15f);

                        // Freccia CIANO CHIARO: Atterraggio da -Y verso pad
                        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.7f);
                        Gizmos.DrawRay(pad.position + dirDown * 4f, -dirDown * 4f);
                    }
                }
            }
        }
    }

    private static bool TryParseBigDouble(string value, out BigDouble result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(value)) return false;
        try
        {
            result = BigDouble.Parse(value);
            return true;
        }
        catch
        {
            result = 0;
            return false;
        }
    }

    #region Logica Colonie & Spedizioni Periodiche Iridio

    private float _colonyUpdateTimer = 0f;
    private const float COLONY_TICK_INTERVAL = 1.0f;

    private void UpdateColonies(float deltaTime)
    {
        _colonyUpdateTimer += deltaTime;
        if (_colonyUpdateTimer < COLONY_TICK_INTERVAL) return;

        float elapsed = _colonyUpdateTimer * (GameManager.Instance != null ? GameManager.Instance.MainLoopTempoScale : 1.0f);
        _colonyUpdateTimer = 0f;

        if (sectorDatabase == null || sectorDatabase.Count == 0) return;

        foreach (var kvp in sectorDatabase)
        {
            var progress = kvp.Value;
            if (progress == null || !progress.isColonized) continue;

            SectorTargetSO sector = allSectors != null ? allSectors.Find(s => s != null && s.id == progress.sectorId) : null;
            if (sector == null) continue;

            float intervalSec = sector.GetColonyShipmentIntervalMinutes() * 60f;
            if (intervalSec <= 0f) intervalSec = 600f; // 10 min fallback

            progress.colonyShipmentTimer += elapsed;

            if (progress.colonyShipmentTimer >= intervalSec)
            {
                progress.colonyShipmentTimer -= intervalSec;

                int baseAmount = sector.GetColonyShipmentIridiumAmount();
                float vaultMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetVaultIridiumMultiplier() : 1.0f;
                float globalIri = (GameManager.Instance != null && GameManager.Instance.globalIridiumYieldMultiplier > 0)
                    ? GameManager.Instance.globalIridiumYieldMultiplier
                    : 1.0f;

                int finalAmount = Mathf.Max(1, Mathf.RoundToInt(baseAmount * vaultMult * globalIri));

                if (CargoShipManager.Instance != null)
                {
                    CargoShipManager.Instance.DispatchCargo(sector, finalAmount);
                }
                else
                {
                    if (GameManager.Instance != null)
                    {
                        GameManager.Instance.AddPureIridium(finalAmount);
                    }

                    if (UIManager.Instance != null)
                    {
                        UIManager.Instance.ShowPureIridiumFeedback(finalAmount);
                    }
                }

                OnColonyShipmentDelivered?.Invoke(sector, finalAmount);
            }
        }
    }

    public int ProcessOfflineColonies(double elapsedSeconds)
    {
        if (sectorDatabase == null || sectorDatabase.Count == 0 || elapsedSeconds <= 0) return 0;

        int totalIridiumGained = 0;

        foreach (var kvp in sectorDatabase)
        {
            var progress = kvp.Value;
            if (progress == null || !progress.isColonized) continue;

            SectorTargetSO sector = allSectors != null ? allSectors.Find(s => s != null && s.id == progress.sectorId) : null;
            if (sector == null) continue;

            float intervalSec = sector.GetColonyShipmentIntervalMinutes() * 60f;
            if (intervalSec <= 0f) intervalSec = 600f;

            double totalTime = progress.colonyShipmentTimer + elapsedSeconds;
            int shipments = (int)(totalTime / intervalSec);
            progress.colonyShipmentTimer = (float)(totalTime % intervalSec);

            if (shipments > 0)
            {
                int baseAmount = sector.GetColonyShipmentIridiumAmount();
                float vaultMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetVaultIridiumMultiplier() : 1.0f;
                float globalIri = (GameManager.Instance != null && GameManager.Instance.globalIridiumYieldMultiplier > 0)
                    ? GameManager.Instance.globalIridiumYieldMultiplier
                    : 1.0f;

                int finalAmountPerShipment = Mathf.Max(1, Mathf.RoundToInt(baseAmount * vaultMult * globalIri));
                totalIridiumGained += finalAmountPerShipment * shipments;
            }
        }

        if (totalIridiumGained > 0 && GameManager.Instance != null)
        {
            GameManager.Instance.AddPureIridium(totalIridiumGained);
        }

        return totalIridiumGained;
    }

    public float GetRemainingTimeUntilColonyShipment(string sectorId)
    {
        if (string.IsNullOrEmpty(sectorId) || sectorDatabase == null) return 0f;
        if (!sectorDatabase.TryGetValue(sectorId, out var progress) || progress == null || !progress.isColonized) return 0f;

        SectorTargetSO sector = allSectors != null ? allSectors.Find(s => s != null && s.id == sectorId) : null;
        if (sector == null) return 0f;

        float intervalSec = sector.GetColonyShipmentIntervalMinutes() * 60f;
        float durationScale = GameManager.Instance != null ? GameManager.Instance.MainLoopDurationScale : 1.0f;
        return Mathf.Max(0f, intervalSec - progress.colonyShipmentTimer) * durationScale;
    }

    /// <summary>
    /// Restituisce il tempo residuo minimo (in secondi) prima del prossimo lancio cargo tra tutte le colonie attive.
    /// Restituisce -1 se non ci sono colonie attive/colonizzate.
    /// </summary>
    public float GetNextColonyShipmentRemainingTime()
    {
        if (sectorDatabase == null || sectorDatabase.Count == 0) return -1f;

        float minRemaining = float.MaxValue;
        bool hasColony = false;

        foreach (var kvp in sectorDatabase)
        {
            var progress = kvp.Value;
            if (progress == null || !progress.isColonized) continue;

            SectorTargetSO sector = allSectors != null ? allSectors.Find(s => s != null && s.id == progress.sectorId) : null;
            if (sector == null) continue;

            float intervalSec = sector.GetColonyShipmentIntervalMinutes() * 60f;
            if (intervalSec <= 0f) intervalSec = 600f;

            float remaining = Mathf.Max(0f, intervalSec - progress.colonyShipmentTimer);
            if (remaining < minRemaining)
            {
                minRemaining = remaining;
                hasColony = true;
            }
        }

        float durationScale = GameManager.Instance != null ? GameManager.Instance.MainLoopDurationScale : 1.0f;
        return hasColony ? (minRemaining * durationScale) : -1f;
    }

    public struct ScheduledColonyShipmentInfo
    {
        public string sectorId;
        public string colonyName;
        public int iridiumAmount;
        public float remainingSeconds;
    }

    /// <summary>
    /// Popola la lista con le prossime spedizioni di Iridio programmate dalle colonie attive,
    /// includendo la durata stimata di avvicinamento al deposito.
    /// </summary>
    public void GetScheduledColonyShipments(List<ScheduledColonyShipmentInfo> results, float approachDurationSeconds = 25f)
    {
        if (results == null) return;
        results.Clear();
        if (sectorDatabase == null || sectorDatabase.Count == 0) return;

        float vaultMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetVaultIridiumMultiplier() : 1.0f;
        float globalIri = (GameManager.Instance != null && GameManager.Instance.globalIridiumYieldMultiplier > 0)
            ? GameManager.Instance.globalIridiumYieldMultiplier
            : 1.0f;
        float durationScale = GameManager.Instance != null ? GameManager.Instance.MainLoopDurationScale : 1.0f;

        foreach (var kvp in sectorDatabase)
        {
            var progress = kvp.Value;
            if (progress == null || !progress.isColonized) continue;

            SectorTargetSO sector = allSectors != null ? allSectors.Find(s => s != null && s.id == progress.sectorId) : null;
            if (sector == null) continue;

            float intervalSec = sector.GetColonyShipmentIntervalMinutes() * 60f;
            if (intervalSec <= 0f) intervalSec = 600f;

            float remaining = Mathf.Max(0f, intervalSec - progress.colonyShipmentTimer) * durationScale + Mathf.Max(0f, approachDurationSeconds);
            int finalAmount = Mathf.Max(1, Mathf.RoundToInt(sector.GetColonyShipmentIridiumAmount() * vaultMult * globalIri));

            results.Add(new ScheduledColonyShipmentInfo
            {
                sectorId = sector.id,
                colonyName = string.IsNullOrEmpty(sector.targetName) ? "Colonia" : sector.targetName,
                iridiumAmount = finalAmount,
                remainingSeconds = remaining
            });
        }
    }

    public bool AreAllTheoriesMaxed(SectorTargetSO target)
    {
        if (target == null || target.theoryPool == null || target.theoryPool.Count == 0) return false;

        bool hasAnyTheory = false;
        for (int i = 0; i < target.theoryPool.Count; i++)
        {
            var item = target.theoryPool[i];
            if (item != null && item.theory != null)
            {
                hasAnyTheory = true;
                if (!theoryDatabase.TryGetValue(item.theory.id, out RuntimeTheory state) || state.level < PhysicalTheorySO.MAX_LEVEL)
                {
                    return false;
                }
            }
        }
        return hasAnyTheory;
    }

    public bool SetOutpostTarget(string outpostSectorId, string targetSectorId) => false;
    public bool ClearOutpostTarget(string outpostSectorId) => false;
    public BigDouble GetOutpostAccumulatedEnergy(string sectorId) => 0;
    public List<SectorTargetSO> GetAdjacentTargetsForOutpost(string outpostSectorId) => new List<SectorTargetSO>();

    public SectorProgressSaveData GetSectorProgress(string sectorId)
    {
        if (string.IsNullOrEmpty(sectorId)) return null;
        sectorDatabase.TryGetValue(sectorId, out var progress);
        return progress;
    }

    public bool IsSectorColonized(string sectorId)
    {
        if (string.IsNullOrEmpty(sectorId)) return false;
        return sectorDatabase.TryGetValue(sectorId, out var progress) && progress != null && progress.isColonized;
    }

    public bool HasActiveWormhole()
    {
        if (sectorDatabase == null) return false;
        foreach (var kvp in sectorDatabase)
        {
            if (kvp.Value != null && kvp.Value.isWormholeOpen) return true;
        }
        return false;
    }

    public float GetWormholeDurationMultiplier(SectorTargetSO target)
    {
        // Se c'è un wormhole attivo e il settore è in Tier 4+ (spazio profondo >= 9.0 AL), riduce la durata del 75%
        if (target != null && (target.tierDistanceLevel >= 4 || target.distanceLightYears >= 9.0f) && HasActiveWormhole())
        {
            return 0.25f; // -75% di durata viaggio
        }
        return 1.0f;
    }

    public SectorTargetSO GetSectorById(string sectorId)
    {
        if (string.IsNullOrEmpty(sectorId) || allSectors == null) return null;
        return allSectors.Find(s => s != null && s.id == sectorId);
    }

    public Vector3 GetLaunchDockPosition()
    {
        if (OrbitalDockManager.Instance != null && OrbitalDockManager.Instance.HasActiveDock)
        {
            Transform pad = OrbitalDockManager.Instance.GetRandomPad();
            if (pad != null) return pad.position;
            return OrbitalDockManager.Instance.transform.position;
        }

        SpaceportHub spaceport = UnityEngine.Object.FindFirstObjectByType<SpaceportHub>();
        if (spaceport != null)
        {
            Transform pad = spaceport.GetRandomPad();
            if (pad != null) return pad.position;
            return spaceport.transform.position;
        }

        OrbitalStructure orbital = UnityEngine.Object.FindFirstObjectByType<OrbitalStructure>();
        if (orbital != null) return orbital.transform.position;

        if (Camera.main != null)
        {
            return (Camera.main.transform.position + Camera.main.transform.forward * 10f).normalized * 1.6f;
        }

        return Vector3.zero;
    }

    #endregion
}