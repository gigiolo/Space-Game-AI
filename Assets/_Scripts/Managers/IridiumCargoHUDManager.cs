using UnityEngine;

/// <summary>
/// Gestore centrale per l'indicatore della nave cargo di iridio nella HUD.
/// Individua il LeftNotificationContainer e vi inserisce l'indicatore basato sul prefab Side_Notification,
/// configurando l'icona dell'iridio e gestendo il ciclo di vita del countdown.
/// </summary>
public class IridiumCargoHUDManager : MonoBehaviour
{
    public static IridiumCargoHUDManager Instance { get; private set; }

    [Header("Abilitazione Indicatore HUD")]
    [Tooltip("Disattivato di default: il countdown dei convogli è ora gestito nel pannello Iridium_state_panel.")]
    [SerializeField] private bool enableHudCountdownIndicator = false;

    [Header("Configurazione UI")]
    [Tooltip("Contenitore verticale delle notifiche a sinistra (LeftNotificationContainer)")]
    public Transform container;

    [Tooltip("Prefab dell'elemento visivo (Side_Notification.prefab)")]
    public GameObject sideNotificationPrefab;

    [Tooltip("Sprite personalizzato dell'iridio (se vuoto, caricato da Resources/Icons/iridium)")]
    public Sprite iridiumSprite;

    [Header("Stato Runtime")]
    [SerializeField] private IridiumCargoHUDItemUI activeIndicatorItem;

    public IridiumCargoHUDItemUI ActiveIndicatorItem => activeIndicatorItem;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (!enableHudCountdownIndicator)
        {
            HideOrRemoveIndicator();
            return;
        }
        EnsureHierarchy();
    }

    private void OnEnable()
    {
        if (!enableHudCountdownIndicator)
        {
            HideOrRemoveIndicator();
            return;
        }
        EnsureHierarchy();
    }

    public void HideOrRemoveIndicator()
    {
        if (activeIndicatorItem != null)
        {
            activeIndicatorItem.gameObject.SetActive(false);
        }

        if (container == null)
        {
            GameObject leftObj = GameObject.Find("UpLeftNotificationContainer") ?? GameObject.Find("LeftNotificationContainer");
            if (leftObj != null) container = leftObj.transform;
        }

        if (container != null)
        {
            Transform legacy = container.Find("IridiumCargo_Notification") ?? container.Find("Cargo_Notification");
            if (legacy != null)
            {
                legacy.gameObject.SetActive(false);
            }
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Metodo statico per garantire l'esistenza del manager nel sistema.
    /// </summary>
    public static void EnsureInstance()
    {
        if (Instance == null)
        {
            var existing = FindFirstObjectByType<IridiumCargoHUDManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
            }
            else
            {
                GameObject managerObj = new GameObject("IridiumCargoHUDManager");
                Instance = managerObj.AddComponent<IridiumCargoHUDManager>();
            }
        }
        Instance.EnsureHierarchy();
    }

    /// <summary>
    /// Assicura che il container esista e che l'indicatore del cargo sia inserito al suo interno.
    /// </summary>
    public void EnsureHierarchy()
    {
        if (!enableHudCountdownIndicator)
        {
            HideOrRemoveIndicator();
            return;
        }

        // 1. Cerca il container se non assegnato
        if (container == null)
        {
            if (StationConstructionHUDManager.Instance != null && StationConstructionHUDManager.Instance.container != null)
            {
                container = StationConstructionHUDManager.Instance.container;
            }

            if (container == null)
            {
                GameObject leftObj = GameObject.Find("UpLeftNotificationContainer") ?? GameObject.Find("LeftNotificationContainer");
                if (leftObj != null)
                {
                    container = leftObj.transform;
                }
            }

            if (container == null)
            {
                Transform parentHUD = null;
                if (UIManager.Instance != null && UIManager.Instance.mainHUDGroup != null)
                {
                    parentHUD = UIManager.Instance.mainHUDGroup.transform;
                }
                else
                {
                    GameObject mainHUDObj = GameObject.Find("MainHUD");
                    if (mainHUDObj != null) parentHUD = mainHUDObj.transform;
                }

                if (parentHUD != null)
                {
                    Transform existingLeft = parentHUD.Find("UpLeftNotificationContainer") ?? parentHUD.Find("LeftNotificationContainer");
                    if (existingLeft != null)
                    {
                        container = existingLeft;
                    }
                }
            }
        }

        if (container == null) return;

        // 2. Verifica se l'indicatore è già presente all'interno del container
        if (activeIndicatorItem == null)
        {
            activeIndicatorItem = container.GetComponentInChildren<IridiumCargoHUDItemUI>(true);

            if (activeIndicatorItem == null)
            {
                Transform existingChild = container.Find("IridiumCargo_Notification");
                if (existingChild == null) existingChild = container.Find("Cargo_Notification");
                if (existingChild != null)
                {
                    activeIndicatorItem = existingChild.GetComponent<IridiumCargoHUDItemUI>();
                    if (activeIndicatorItem == null)
                    {
                        activeIndicatorItem = existingChild.gameObject.AddComponent<IridiumCargoHUDItemUI>();
                    }
                }
            }
        }

        // 3. Se non esiste, istanzialo dal prefab Side_Notification
        if (activeIndicatorItem == null)
        {
            SpawnCargoIndicator();
        }
        else
        {
            ConfigureIndicatorItem(activeIndicatorItem);
        }
    }

    private void SpawnCargoIndicator()
    {
        if (container == null) return;

        if (sideNotificationPrefab == null)
        {
            sideNotificationPrefab = Resources.Load<GameObject>("Prefabs_UI/Side_Notification");
            if (sideNotificationPrefab == null)
            {
                sideNotificationPrefab = Resources.Load<GameObject>("Side_Notification");
            }

#if UNITY_EDITOR
            if (sideNotificationPrefab == null)
            {
                sideNotificationPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs_UI/Side_Notification.prefab");
            }
#endif
        }

        if (sideNotificationPrefab == null)
        {
            Debug.LogWarning("[IridiumCargoHUDManager] Impossibile trovare il prefab Side_Notification!");
            return;
        }

        GameObject instance = Instantiate(sideNotificationPrefab, container);
        instance.name = "IridiumCargo_Notification";

        // Posizionalo in cima al VerticalLayoutGroup per massima visibilità
        instance.transform.SetAsFirstSibling();

        IridiumCargoHUDItemUI itemUI = instance.GetComponent<IridiumCargoHUDItemUI>();
        if (itemUI == null)
        {
            itemUI = instance.AddComponent<IridiumCargoHUDItemUI>();
        }

        activeIndicatorItem = itemUI;
        ConfigureIndicatorItem(itemUI);
    }

    private void ConfigureIndicatorItem(IridiumCargoHUDItemUI itemUI)
    {
        if (itemUI == null) return;

        if (iridiumSprite != null)
        {
            itemUI.iridiumSprite = iridiumSprite;
        }

        itemUI.SetupComponents();
        itemUI.ApplyIridiumVisuals();
        itemUI.UpdateCountdownDisplay();
    }

    private void Update()
    {
        if (!enableHudCountdownIndicator) return;

        if (activeIndicatorItem == null)
        {
            EnsureHierarchy();
            return;
        }

        activeIndicatorItem.UpdateCountdownDisplay();
    }
}
