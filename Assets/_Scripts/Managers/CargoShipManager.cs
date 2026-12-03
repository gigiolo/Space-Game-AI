// --- File: _Scripts/Managers/CargoShipManager.cs ---
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestore centrale e coda di arrivo per le Navi Cargo dell'Iridio provenienti dalle colonie.
/// Garantisce:
/// 1. Esecuzione sequenziale: se più colonie inviano l'iridio contemporaneamente, le navi cargo
///    vengono accodate e arrivano una dopo l'altra senza sovrapporsi sopra il deposito.
/// 2. Integrazione con IridiumVaultController, IridiumShardPool e ShipTerminalController.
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

    [Header("Parametri Coda & Attesa tra Spedizioni")]
    [Tooltip("Pausa minima di sicurezza tra la partenza di un cargo e l'arrivo del successivo nella coda")]
    [SerializeField] private float delayBetweenDeliveries = 1.0f;

    [Header("Debug & Monitoraggio Coda")]
    [SerializeField] private bool isDelivering = false;
    [SerializeField] private int queuedCount = 0;

    private readonly Queue<DeliveryRequest> _queue = new Queue<DeliveryRequest>();
    private CargoShipFlight _activeCargoShip;

    public bool IsDelivering => isDelivering;
    public int QueuedDeliveriesCount => _queue.Count;
    public CargoShipFlight ActiveCargoShip => _activeCargoShip;
    public bool HasActiveCargo => _activeCargoShip != null && _activeCargoShip.CurrentState != CargoShipFlight.CargoState.Idle && _activeCargoShip.CurrentState != CargoShipFlight.CargoState.Completed;
    public float ActiveCargoRemainingApproachTime => _activeCargoShip != null ? _activeCargoShip.RemainingApproachTime : 0f;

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
        IridiumCargoHUDManager.EnsureInstance();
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

        if (!isDelivering)
        {
            ProcessNextInQueue();
        }
    }

    /// <summary>
    /// Overload compatibile che accetta direttamente il SectorTargetSO della colonia.
    /// </summary>
    public void DispatchCargo(SectorTargetSO colonySector, int iridiumAmount, Action onComplete = null)
    {
        string sectorName = colonySector != null ? colonySector.targetName : "Colonia";
        DispatchCargo(sectorName, iridiumAmount, onComplete);
    }

    private void ProcessNextInQueue()
    {
        if (_queue.Count == 0)
        {
            isDelivering = false;
            queuedCount = 0;
            return;
        }

        isDelivering = true;
        queuedCount = _queue.Count;
        DeliveryRequest current = _queue.Dequeue();

        SpawnAndLaunchCargo(current);
    }

    private void SpawnAndLaunchCargo(DeliveryRequest request)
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
            // Placeholder procedurale immediato se il prefab non è ancora stato assegnato
            shipInstance = new GameObject($"CargoShip_{request.colonyName}");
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
        _activeCargoShip = flight;

        flight.BeginDelivery(request.colonyName, request.iridiumAmount, () =>
        {
            _activeCargoShip = null;
            request.onComplete?.Invoke();

            // Attende la pausa di sicurezza prima di far arrivare la prossima nave cargo
            StartCoroutine(WaitAndProcessNext());
        });
    }

    private System.Collections.IEnumerator WaitAndProcessNext()
    {
        if (delayBetweenDeliveries > 0f)
        {
            yield return new WaitForSeconds(delayBetweenDeliveries);
        }

        ProcessNextInQueue();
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
