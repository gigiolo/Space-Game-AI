// --- File: _Scripts/Managers/CargoShipManager.cs ---
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestore centrale e coda di arrivo per le Navi Cargo dell'Iridio provenienti dalle colonie.
/// Garantisce:
/// 1. Esecuzione sequenziale: se più colonie inviano l'iridio contemporaneamente, le navi cargo
///    vengono accodate e arrivano una dopo l'altra senza sovrapporsi sopra il deposito.
/// 2. Integrazione con IridiumVaultController e IridiumShardPool.
/// 3. API pubblica invocabile dal ciclo a tempo delle colonie in fase di implementazione parallela.
/// </summary>
public class CargoShipManager : MonoBehaviour
{
    private static CargoShipManager _instance;
    public static CargoShipManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<CargoShipManager>(FindObjectsInactive.Include);
                if (_instance == null)
                {
                    GameObject go = new GameObject("CargoShipManager");
                    _instance = go.AddComponent<CargoShipManager>();
                }
            }
            return _instance;
        }
        private set => _instance = value;
    }

    [System.Serializable]
    public class DeliveryRequest
    {
        public string colonyName;
        public int iridiumAmount;
        public Action onComplete;

        public DeliveryRequest(string name, int amount, Action callback = null)
        {
            colonyName = name;
            iridiumAmount = amount;
            onComplete = callback;
        }
    }

    [Header("Prefab & Aspetto Nave Cargo")]
    [Tooltip("Prefab personalizzato della nave cargo con componente CargoShipFlight (se vuoto, cerca Cargo_Spaceship.prefab)")]
    [SerializeField] private GameObject cargoShipPrefab;

    [Tooltip("Scala o moltiplicatore della nave cargo nello spazio (regolabile da piccolissima a grande)")]
    [Range(0.005f, 2.0f)]
    [SerializeField] private float cargoShipScale = 1.0f;

    [Header("Parametri Formazione & Coda (Max 3 Navi)")]
    [Tooltip("Numero massimo di navi cargo che possono arrivare e scaricare contemporaneamente (consigliato: 3)")]
    [Range(1, 3)]
    [SerializeField] private int maxSimultaneousCargoShips = 3;

    [Tooltip("Pausa minima di sicurezza quando si libera uno slot prima di far partire una nave in coda")]
    [SerializeField] private float delayBetweenDeliveries = 1.0f;

    [Header("Debug & Monitoraggio Coda")]
    [SerializeField] private bool isDelivering = false;
    [SerializeField] private int activeSlotCount = 0;
    [SerializeField] private int queuedCount = 0;

    private readonly Queue<DeliveryRequest> _queue = new Queue<DeliveryRequest>();
    private readonly CargoShipFlight[] _dockSlots = new CargoShipFlight[3];
    private readonly List<CargoShipFlight> _departingShips = new List<CargoShipFlight>();

    public struct ActiveOrQueuedConvoyInfo
    {
        public string colonyName;
        public int iridiumAmount;
        public float remainingSeconds;
        public CargoShipFlight.CargoState state;
        public bool isQueued;
    }

    public bool IsDelivering => isDelivering;
    public int QueuedDeliveriesCount => _queue.Count;
    public int ActiveCargoCount => GetOccupiedSlotCount();
    public CargoShipFlight ActiveCargoShip => GetPrimaryActiveShip();
    public bool HasActiveCargo => ActiveCargoShip != null && ActiveCargoShip.CurrentState != CargoShipFlight.CargoState.Idle && ActiveCargoShip.CurrentState != CargoShipFlight.CargoState.Completed;
    public float ActiveCargoRemainingApproachTime => GetMinRemainingApproachTime();

    /// <summary>
    /// Popola la lista con i convogli attualmente in arrivo/scarico o in coda di attracco.
    /// </summary>
    public void GetActiveAndQueuedConvoys(List<ActiveOrQueuedConvoyInfo> results)
    {
        if (results == null) return;
        results.Clear();

        float defaultApproach = 25f;
        float soonestSlotFreeTime = 0f;
        bool hasOccupiedSlot = false;

        for (int i = 0; i < _dockSlots.Length; i++)
        {
            CargoShipFlight ship = _dockSlots[i];
            if (ship == null) continue;

            CargoShipFlight.CargoState st = ship.CurrentState;
            if (st == CargoShipFlight.CargoState.Approaching ||
                st == CargoShipFlight.CargoState.Hovering ||
                st == CargoShipFlight.CargoState.Discharging)
            {
                float rem = st == CargoShipFlight.CargoState.Approaching ? ship.RemainingApproachTime : 0f;
                defaultApproach = ship.ApproachDuration;
                results.Add(new ActiveOrQueuedConvoyInfo
                {
                    colonyName = string.IsNullOrEmpty(ship.ColonyName) ? "Colonia" : ship.ColonyName,
                    iridiumAmount = ship.IridiumAmount,
                    remainingSeconds = rem,
                    state = st,
                    isQueued = false
                });

                float estFree = rem + ship.preDischargeDelay + ship.postDischargeDelay + 2.5f;
                if (!hasOccupiedSlot || estFree < soonestSlotFreeTime)
                {
                    soonestSlotFreeTime = estFree;
                    hasOccupiedSlot = true;
                }
            }
        }

        if (_queue.Count > 0)
        {
            int queueIdx = 0;
            foreach (var req in _queue)
            {
                if (req == null) continue;
                float estWait = (hasOccupiedSlot ? soonestSlotFreeTime : 0f)
                              + delayBetweenDeliveries * (queueIdx + 1)
                              + defaultApproach;
                results.Add(new ActiveOrQueuedConvoyInfo
                {
                    colonyName = string.IsNullOrEmpty(req.colonyName) ? "Colonia" : req.colonyName,
                    iridiumAmount = req.iridiumAmount,
                    remainingSeconds = estWait,
                    state = CargoShipFlight.CargoState.Idle,
                    isQueued = true
                });
                queueIdx++;
            }
        }
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
    }

    private void Start()
    {
        // L'indicatore continuo del countdown in HUD è stato sostituito da IridiumStatePanelUI.
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    /// <summary>
    /// Punto d'ingresso principale per le colonie: accoda o avvia la consegna dell'iridio tramite nave cargo.
    /// </summary>
    /// <param name="colonyName">Nome della colonia o del settore di provenienza</param>
    /// <param name="iridiumAmount">Quantità di iridio puro trasportata</param>
    /// <param name="onComplete">Callback opzionale invocata a consegna e ripartenza ultimata</param>
    public void DispatchCargo(string colonyName, int iridiumAmount, Action onComplete = null)
    {
        if (iridiumAmount <= 0) return;

        DeliveryRequest request = new DeliveryRequest(colonyName, iridiumAmount, onComplete);
        _queue.Enqueue(request);
        queuedCount = _queue.Count;

        ProcessQueue();
    }

    /// <summary>
    /// Overload compatibile che accetta direttamente il SectorTargetSO della colonia.
    /// </summary>
    public void DispatchCargo(SectorTargetSO colonySector, int iridiumAmount, Action onComplete = null)
    {
        string sectorName = colonySector != null ? colonySector.targetName : "Colonia";
        DispatchCargo(sectorName, iridiumAmount, onComplete);
    }

    private void ProcessQueue()
    {
        int maxSlots = Mathf.Clamp(maxSimultaneousCargoShips, 1, _dockSlots.Length);

        while (_queue.Count > 0)
        {
            int freeSlot = FindFirstFreeSlot(maxSlots);
            if (freeSlot < 0)
            {
                break;
            }

            DeliveryRequest current = _queue.Dequeue();
            SpawnAndLaunchCargo(current, freeSlot);
        }

        UpdateDeliveryState();
    }

    private int FindFirstFreeSlot(int maxSlots)
    {
        for (int i = 0; i < maxSlots; i++)
        {
            if (_dockSlots[i] == null)
            {
                return i;
            }
        }
        return -1;
    }

    private int GetOccupiedSlotCount()
    {
        int count = 0;
        for (int i = 0; i < _dockSlots.Length; i++)
        {
            if (_dockSlots[i] != null) count++;
        }
        return count;
    }

    private void UpdateDeliveryState()
    {
        activeSlotCount = GetOccupiedSlotCount();
        queuedCount = _queue.Count;
        isDelivering = activeSlotCount > 0 || _departingShips.Count > 0;
    }

    private CargoShipFlight GetPrimaryActiveShip()
    {
        CargoShipFlight best = null;
        float bestTime = float.MaxValue;

        for (int i = 0; i < _dockSlots.Length; i++)
        {
            CargoShipFlight ship = _dockSlots[i];
            if (ship == null) continue;

            if (ship.CurrentState == CargoShipFlight.CargoState.Hovering ||
                ship.CurrentState == CargoShipFlight.CargoState.Discharging)
            {
                return ship;
            }

            if (ship.RemainingApproachTime < bestTime)
            {
                bestTime = ship.RemainingApproachTime;
                best = ship;
            }
        }

        if (best != null) return best;

        for (int i = 0; i < _departingShips.Count; i++)
        {
            if (_departingShips[i] != null) return _departingShips[i];
        }

        return null;
    }

    private float GetMinRemainingApproachTime()
    {
        float minTime = float.MaxValue;
        bool found = false;

        for (int i = 0; i < _dockSlots.Length; i++)
        {
            CargoShipFlight ship = _dockSlots[i];
            if (ship == null) continue;

            if (ship.CurrentState == CargoShipFlight.CargoState.Hovering ||
                ship.CurrentState == CargoShipFlight.CargoState.Discharging)
            {
                return 0f;
            }

            if (ship.CurrentState == CargoShipFlight.CargoState.Approaching)
            {
                minTime = Mathf.Min(minTime, ship.RemainingApproachTime);
                found = true;
            }
        }

        return found ? minTime : 0f;
    }

    private void SpawnAndLaunchCargo(DeliveryRequest request, int slotIndex)
    {
        if (cargoShipPrefab == null)
        {
            cargoShipPrefab = Resources.Load<GameObject>("Space_Structures_Prefabs/Cargo_Spaceship");
            if (cargoShipPrefab == null)
            {
                cargoShipPrefab = Resources.Load<GameObject>("Cargo_Spaceship");
            }

            #if UNITY_EDITOR
            if (cargoShipPrefab == null)
            {
                cargoShipPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs_UI/Space_Structures_Prefabs/Cargo_Spaceship.prefab");
            }
            #endif
        }

        GameObject shipInstance;

        if (cargoShipPrefab != null)
        {
            shipInstance = Instantiate(cargoShipPrefab);
        }
        else
        {
            shipInstance = new GameObject($"CargoShip_{request.colonyName}_Slot{slotIndex}");
            shipInstance.AddComponent<CargoShipFlight>();
        }

        CargoShipFlight flight = shipInstance.GetComponent<CargoShipFlight>();
        if (flight == null)
        {
            flight = shipInstance.AddComponent<CargoShipFlight>();
            CargoShipFlight sceneTemplate = GetComponent<CargoShipFlight>();
            if (sceneTemplate != null)
            {
                flight.CopySettingsFrom(sceneTemplate);
            }
        }

        flight.cargoScale = cargoShipScale;
        _dockSlots[slotIndex] = flight;
        UpdateDeliveryState();

        flight.BeginDelivery(
            request.colonyName,
            request.iridiumAmount,
            slotIndex,
            onSlotReleased: () =>
            {
                if (_dockSlots[slotIndex] == flight)
                {
                    _dockSlots[slotIndex] = null;
                    if (!_departingShips.Contains(flight))
                    {
                        _departingShips.Add(flight);
                    }
                    UpdateDeliveryState();
                    StartCoroutine(WaitAndProcessNext());
                }
            },
            onCompleted: () =>
            {
                if (_dockSlots[slotIndex] == flight)
                {
                    _dockSlots[slotIndex] = null;
                }
                _departingShips.Remove(flight);
                UpdateDeliveryState();
                request.onComplete?.Invoke();
            });
    }

    private System.Collections.IEnumerator WaitAndProcessNext()
    {
        if (delayBetweenDeliveries > 0f)
        {
            yield return new WaitForSeconds(delayBetweenDeliveries);
        }

        ProcessQueue();
    }

    #region Metodi di Test e ContextMenu per l'Inspector

    [ContextMenu("Test Dispatch (Alpha Centauri - 15 Iridio)")]
    public void TestDispatchAlpha()
    {
        DispatchCargo("Alpha Centauri Prime", 15);
    }

    [ContextMenu("Test Dispatch (Kepler-452b - 50 Iridio)")]
    public void TestDispatchKepler()
    {
        DispatchCargo("Kepler-452b", 50);
    }

    [ContextMenu("Test Coda Multipla (3 Navi Consecutive)")]
    public void TestQueueMultiple()
    {
        DispatchCargo("Avamposto Marte", 12);
        DispatchCargo("Colonia Titano", 25);
        DispatchCargo("Stazione Europa", 40);
    }

    #endregion
}
