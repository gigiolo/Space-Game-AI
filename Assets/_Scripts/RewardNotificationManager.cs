using System.Collections.Generic;
using UnityEngine;
using BreakInfinity;

[System.Serializable]
public class IridiumSurplusScenario
{
    [Tooltip("Titolo della notifica ({sector} viene sostituito col nome del settore).")]
    public string titleTemplate = "Sovrapproduzione — {sector}";

    [TextArea(2, 5)]
    [Tooltip("Descrizione della notifica ({sector} e {amount} vengono sostituiti dinamicamente).")]
    public string descriptionTemplate =
        "Le trivelle di <b><color=#00E5FF>{sector}</color></b> hanno intercettato un filone cristallino ad alta purezza.\n\n" +
        "Un convoglio cargo straordinario è pronto al lancio verso il deposito.\n\n" +
        "<color=#00E5FF>Carico stimato: +{amount} Iridio Puro</color>";

    [Tooltip("Moltiplicatore specifico di questo evento sul carico bonus.")]
    public float loadMultiplier = 1.0f;
}

public class RewardNotificationManager : MonoBehaviour
{
    [Header("Riferimenti")]
    [Tooltip("Il NotificationManager a cui inviare le notifiche generate.")]
    public NotificationManager notificationManager;
    [Tooltip("Il GameManager per accedere ai dati economici.")]
    public GameManager gameManager;

    [Header("Configurazione Ricompensa Energia")]
    [Tooltip("Ogni quanti secondi di gioco attivo generare una notifica premio energia.")]
    public float rewardIntervalSeconds = 60f;

    [Tooltip("Fattore per cui moltiplicare la produzione di energia al secondo per calcolare il premio.")]
    public float rewardMultiplier = 15f;

    [Tooltip("Quante notifiche premio energia si possono accumulare prima di smettere di generarne.")]
    public int maxAccumulableNotifications = 2;

    [Header("Configurazione Bonus Iridio (Nave Cargo)")]
    [Tooltip("Abilita gli eventi straordinari di sovrapproduzione iridio con invio di nave cargo dedicata.")]
    public bool enableIridiumCargoBonus = true;

    [Tooltip("Se true, i bonus iridio arrivano solo dopo aver colonizzato almeno un settore.")]
    public bool requireColonizedSector = true;

    [Tooltip("Intervallo minimo (in secondi) tra un convoglio bonus di iridio e il successivo.")]
    public float minIridiumIntervalSeconds = 240f;

    [Tooltip("Intervallo massimo (in secondi) tra un convoglio bonus di iridio e il successivo.")]
    public float maxIridiumIntervalSeconds = 420f;

    [Tooltip("Numero massimo di notifiche convoglio iridio accumulabili contemporaneamente.")]
    public int maxAccumulableIridiumNotifications = 1;

    [Tooltip("Moltiplicatore minimo applicato al carico standard della colonia scelta.")]
    public float iridiumColonyMultiplierMin = 0.75f;

    [Tooltip("Moltiplicatore massimo applicato al carico standard della colonia scelta.")]
    public float iridiumColonyMultiplierMax = 1.25f;

    [Tooltip("Quantità minima garantita di iridio per un convoglio bonus.")]
    public int minIridiumReward = 3;

    [Tooltip("Quantità base usata se requireColonizedSector è disattivato e non esistono ancora colonie.")]
    public int fallbackIridiumReward = 5;

    [Tooltip("Scenari narrativi per i surplus di iridio (se vuoto, usa i preset di default).")]
    public List<IridiumSurplusScenario> iridiumSurplusScenarios = new List<IridiumSurplusScenario>();

    public float Timer { get; private set; }
    public int CurrentNotificationCount { get; private set; } = 0;

    public float IridiumTimer { get; private set; }
    public float NextIridiumIntervalSeconds { get; private set; }
    public int CurrentIridiumNotificationCount { get; private set; } = 0;

    private static readonly IridiumSurplusScenario[] DefaultIridiumScenarios = new IridiumSurplusScenario[]
    {
        new IridiumSurplusScenario
        {
            titleTemplate = "Sovrapproduzione — {sector}",
            descriptionTemplate =
                "Le trivelle di <b><color=#00E5FF>{sector}</color></b> hanno intercettato un filone cristallino ad altissima purezza.\n\n" +
                "Un convoglio cargo straordinario è pronto al lancio verso il deposito.\n\n" +
                "<color=#00E5FF>Carico stimato: +{amount} Iridio Puro</color>",
            loadMultiplier = 1.15f
        },
        new IridiumSurplusScenario
        {
            titleTemplate = "Picco Estrattivo — {sector}",
            descriptionTemplate =
                "Micro-fratture tettoniche su <b><color=#00E5FF>{sector}</color></b> hanno esposto nuovi giacimenti di iridio puro.\n\n" +
                "Autorizzare l'attracco della nave cargo d'emergenza?\n\n" +
                "<color=#00E5FF>Carico stimato: +{amount} Iridio Puro</color>",
            loadMultiplier = 1.0f
        },
        new IridiumSurplusScenario
        {
            titleTemplate = "Surplus Logistico — {sector}",
            descriptionTemplate =
                "I droni estrattori di <b><color=#00E5FF>{sector}</color></b> hanno completato il ciclo in anticipo grazie a condizioni orbitali ideali.\n\n" +
                "Carico extra pronto per il trasferimento immediato.\n\n" +
                "<color=#00E5FF>Carico extra: +{amount} Iridio Puro</color>",
            loadMultiplier = 0.90f
        },
        new IridiumSurplusScenario
        {
            titleTemplate = "Sacca Raffinata — {sector}",
            descriptionTemplate =
                "Rilevata sacca di iridio non ossidato nel sottosuolo di <b><color=#00E5FF>{sector}</color></b>.\n\n" +
                "La nave cargo attende il via libera per entrare in orbita di scarico.\n\n" +
                "<color=#00E5FF>Carico stimato: +{amount} Iridio Puro</color>",
            loadMultiplier = 1.25f
        }
    };

    private readonly List<SectorTargetSO> _colonizedSectorsScratch = new List<SectorTargetSO>();

    private void Start()
    {
        if (notificationManager == null) notificationManager = NotificationManager.Instance;
        if (gameManager == null) gameManager = GameManager.Instance;

        NextIridiumIntervalSeconds = RollNextIridiumInterval();
    }

    private void Update()
    {
        UpdateEnergyBonusTimer();
        UpdateIridiumCargoBonusTimer();
    }

    public void LoadState(float timer)
    {
        Timer = timer;
    }

    public void LoadIridiumState(float iridiumTimer)
    {
        IridiumTimer = Mathf.Max(0f, iridiumTimer);
        if (NextIridiumIntervalSeconds <= 0f)
        {
            NextIridiumIntervalSeconds = RollNextIridiumInterval();
        }
    }

    private void UpdateEnergyBonusTimer()
    {
        Timer += Time.deltaTime;

        if (Timer >= rewardIntervalSeconds)
        {
            Timer -= rewardIntervalSeconds;
            GenerateRewardNotification();
        }
    }

    private void UpdateIridiumCargoBonusTimer()
    {
        if (!CanProgressIridiumBonusTimer()) return;

        if (NextIridiumIntervalSeconds <= 0f)
        {
            NextIridiumIntervalSeconds = RollNextIridiumInterval();
        }

        IridiumTimer += Time.deltaTime;

        if (IridiumTimer >= NextIridiumIntervalSeconds)
        {
            IridiumTimer = 0f;
            NextIridiumIntervalSeconds = RollNextIridiumInterval();
            GenerateIridiumCargoNotification(false);
        }
    }

    private bool CanProgressIridiumBonusTimer()
    {
        if (!enableIridiumCargoBonus) return false;
        if (CurrentIridiumNotificationCount >= maxAccumulableIridiumNotifications) return false;
        if (!OrbitalStationManager.IsIridiumVaultReady()) return false;
        if (IsInInterplanetaryTransit()) return false;

        if (requireColonizedSector && !HasAnyColonizedSector())
        {
            return false;
        }

        return true;
    }

    private float RollNextIridiumInterval()
    {
        float minSec = Mathf.Max(15f, minIridiumIntervalSeconds);
        float maxSec = Mathf.Max(minSec, maxIridiumIntervalSeconds);
        return Random.Range(minSec, maxSec);
    }

    private void GenerateRewardNotification()
    {
        if (CurrentNotificationCount >= maxAccumulableNotifications)
        {
            Debug.Log("Limite notifiche raggiunto. Nessuna nuova notifica verrà generata.");
            return;
        }

        if (notificationManager == null) notificationManager = NotificationManager.Instance;
        if (gameManager == null) gameManager = GameManager.Instance;
        if (notificationManager == null || gameManager == null) return;

        // Calcolo della ricompensa
        BigDouble energyProductionRate = gameManager.EffectiveIncomePerSec;
        BigDouble rewardAmount = energyProductionRate * rewardMultiplier;

        if (rewardAmount <= 0)
        {
            Debug.Log("Produzione di energia a zero. Nessuna ricompensa generata.");
            return;
        }

        // Creazione dei dati per la notifica
        Sprite notifIcon = notificationManager.GetCategoryIcon(NotificationCategory.EnergyBonus)
            ?? notificationManager.moneyIcon
            ?? notificationManager.giftIcon;

        NotificationData data = new NotificationData(
            "Bonus Energia!",
            $"Hai ricevuto {NumberFormatter.Format(rewardAmount)} energia bonus!",
            notifIcon,
            () =>
            {
                if (gameManager != null) gameManager.AddEnergy(rewardAmount);
                CurrentNotificationCount = Mathf.Max(0, CurrentNotificationCount - 1);
            },
            false,
            "Riscuoti",
            "",
            NotificationCategory.EnergyBonus,
            null,
            null,
            () =>
            {
                CurrentNotificationCount = Mathf.Max(0, CurrentNotificationCount - 1);
            }
        );

        // Invio della notifica al sistema
        if (notificationManager.SpawnNotification(data) != null)
        {
            CurrentNotificationCount++;
            Debug.Log($"Notifica premio generata con {NumberFormatter.Format(rewardAmount)} energia.");
        }
    }

    public bool TryTriggerIridiumCargoBonusNow(bool ignoreColonyRequirement = false)
    {
        return GenerateIridiumCargoNotification(ignoreColonyRequirement);
    }

    private bool GenerateIridiumCargoNotification(bool ignoreColonyRequirement)
    {
        if (CurrentIridiumNotificationCount >= maxAccumulableIridiumNotifications)
        {
            return false;
        }

        if (!OrbitalStationManager.IsIridiumVaultReady())
        {
            return false;
        }

        if (IsInInterplanetaryTransit())
        {
            return false;
        }

        if (notificationManager == null) notificationManager = NotificationManager.Instance;
        if (notificationManager == null) return false;

        SectorTargetSO targetSector = PickRandomColonizedSector();
        if (targetSector == null && requireColonizedSector && !ignoreColonyRequirement)
        {
            return false;
        }

        string sectorName = targetSector != null && !string.IsNullOrEmpty(targetSector.targetName)
            ? targetSector.targetName
            : "Settore Orbitale";

        IridiumSurplusScenario scenario = PickRandomScenario();
        int iridiumAmount = CalculateBonusIridiumAmount(targetSector, scenario);

        string title = (scenario.titleTemplate ?? "Sovrapproduzione — {sector}")
            .Replace("{sector}", sectorName)
            .Replace("{amount}", iridiumAmount.ToString());

        string description = (scenario.descriptionTemplate ?? "Convoglio extra da {sector}: +{amount} Iridio Puro.")
            .Replace("{sector}", sectorName)
            .Replace("{amount}", iridiumAmount.ToString());

        Sprite notifIcon = notificationManager.GetCategoryIcon(NotificationCategory.IridiumBonus)
            ?? notificationManager.iridiumBonusIcon
            ?? Resources.Load<Sprite>("Icons/iridium")
            ?? notificationManager.giftIcon;

        NotificationData data = new NotificationData(
            title,
            description,
            notifIcon,
            () =>
            {
                CurrentIridiumNotificationCount = Mathf.Max(0, CurrentIridiumNotificationCount - 1);
                DispatchBonusIridiumCargo(sectorName, iridiumAmount);
            },
            false,
            "Autorizza Attracco",
            "",
            NotificationCategory.IridiumBonus,
            null,
            null,
            () =>
            {
                CurrentIridiumNotificationCount = Mathf.Max(0, CurrentIridiumNotificationCount - 1);
            }
        );

        if (notificationManager.SpawnNotification(data) != null)
        {
            CurrentIridiumNotificationCount++;
            Debug.Log($"[RewardNotificationManager] Notifica convoglio bonus iridio generata ({sectorName}, +{iridiumAmount} Iridio).");
            return true;
        }

        return false;
    }

    private void DispatchBonusIridiumCargo(string sectorName, int iridiumAmount)
    {
        if (iridiumAmount <= 0) return;

        if (!IsInInterplanetaryTransit() && CargoShipManager.Instance != null && OrbitalStationManager.IsIridiumVaultReady())
        {
            string cargoOrigin = $"Surplus {sectorName}";
            CargoShipManager.Instance.DispatchCargo(cargoOrigin, iridiumAmount);
            return;
        }

        // Fallback di sicurezza se il giocatore è entrato in transito o il CargoShipManager non è presente
        if (gameManager == null) gameManager = GameManager.Instance;
        if (gameManager != null)
        {
            gameManager.AddPureIridium(iridiumAmount);
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowPureIridiumFeedback(iridiumAmount);
        }
    }

    private int CalculateBonusIridiumAmount(SectorTargetSO sector, IridiumSurplusScenario scenario)
    {
        int baseAmount = sector != null
            ? sector.GetColonyShipmentIridiumAmount()
            : Mathf.Max(1, fallbackIridiumReward);

        float vaultMult = StationBonuses.Instance != null
            ? StationBonuses.Instance.GetVaultIridiumMultiplier()
            : 1.0f;

        if (gameManager == null) gameManager = GameManager.Instance;
        float globalIri = (gameManager != null && gameManager.globalIridiumYieldMultiplier > 0f)
            ? gameManager.globalIridiumYieldMultiplier
            : 1.0f;

        float minMult = Mathf.Max(0.1f, iridiumColonyMultiplierMin);
        float maxMult = Mathf.Max(minMult, iridiumColonyMultiplierMax);
        float variance = Random.Range(minMult, maxMult);
        float scenarioMult = scenario != null && scenario.loadMultiplier > 0f ? scenario.loadMultiplier : 1.0f;

        int computed = Mathf.RoundToInt(baseAmount * vaultMult * globalIri * variance * scenarioMult);
        return Mathf.Max(Mathf.Max(1, minIridiumReward), computed);
    }

    private IridiumSurplusScenario PickRandomScenario()
    {
        if (iridiumSurplusScenarios != null && iridiumSurplusScenarios.Count > 0)
        {
            return iridiumSurplusScenarios[Random.Range(0, iridiumSurplusScenarios.Count)];
        }

        return DefaultIridiumScenarios[Random.Range(0, DefaultIridiumScenarios.Length)];
    }

    private bool HasAnyColonizedSector()
    {
        if (DroneManager.Instance == null || DroneManager.Instance.sectorDatabase == null) return false;

        foreach (var kvp in DroneManager.Instance.sectorDatabase)
        {
            if (kvp.Value != null && kvp.Value.isColonized)
            {
                return true;
            }
        }

        return false;
    }

    private SectorTargetSO PickRandomColonizedSector()
    {
        _colonizedSectorsScratch.Clear();

        if (DroneManager.Instance == null || DroneManager.Instance.sectorDatabase == null)
        {
            return null;
        }

        foreach (var kvp in DroneManager.Instance.sectorDatabase)
        {
            var progress = kvp.Value;
            if (progress == null || !progress.isColonized) continue;

            SectorTargetSO sector = DroneManager.Instance.GetSectorById(progress.sectorId);
            if (sector != null)
            {
                _colonizedSectorsScratch.Add(sector);
            }
        }

        if (_colonizedSectorsScratch.Count == 0) return null;
        return _colonizedSectorsScratch[Random.Range(0, _colonizedSectorsScratch.Count)];
    }

    private static bool IsInInterplanetaryTransit()
    {
        if (InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit)
        {
            return true;
        }

        if (PlanetManager.Instance != null && (PlanetManager.Instance.isTraveling || PlanetManager.Instance.pendingLanding))
        {
            return true;
        }

        return false;
    }

    [ContextMenu("Test Spawn Bonus Iridio (Nave Cargo)")]
    public void TestSpawnIridiumCargoBonus()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[RewardNotificationManager] Esegui questo test in Play Mode.");
            return;
        }

        if (!TryTriggerIridiumCargoBonusNow(true))
        {
            Debug.LogWarning("[RewardNotificationManager] Impossibile generare il bonus iridio: verifica che il Magazzino Iridio sia costruito, che il gioco non sia in transito e che il cap notifiche non sia pieno.");
        }
    }
}
