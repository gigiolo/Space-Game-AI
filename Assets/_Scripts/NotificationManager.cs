// --- File: _Scripts\NotificationManager.cs ---
using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class NotificationCategoryStyle
{
    public NotificationCategory category;
    [Tooltip("Nome descrittivo della categoria")]
    public string categoryName;
    [Tooltip("Icona predefinita mostrata per questa categoria")]
    public Sprite defaultIcon;
    [Tooltip("Colore dell'anello esterno")]
    public Color ringColor = new Color(0.7372549f, 0.07450981f, 0.99607843f, 1f); // #BC13FE (viola predefinito)
    [Tooltip("Colore dell'icona interna")]
    public Color iconColor = new Color(0.7372549f, 0.07450981f, 0.99607843f, 1f); // #BC13FE (viola predefinito)

    public NotificationCategoryStyle()
    {
        ringColor = NotificationManager.DEFAULT_PURPLE;
        iconColor = NotificationManager.DEFAULT_PURPLE;
    }

    public NotificationCategoryStyle(NotificationCategory cat, string name, Sprite icon, Color? ring = null, Color? iconCol = null)
    {
        category = cat;
        categoryName = name;
        defaultIcon = icon;
        ringColor = ring ?? NotificationManager.DEFAULT_PURPLE;
        iconColor = iconCol ?? NotificationManager.DEFAULT_PURPLE;
    }
}

public class NotificationManager : MonoBehaviour
{
    public static NotificationManager Instance;

    public static readonly Color DEFAULT_PURPLE = new Color(0.7372549f, 0.07450981f, 0.99607843f, 1f);

    public const string LOGISTICS_NOTIFICATION_ID = "LOGISTICS_BOTTLENECK";
    public const string THEORY_NOTIFICATION_PREFIX = "THEORY_READY_";

    [Header("Configurazione UI")]
    public Transform notificationContainer; 
    public NotificationButtonUI buttonPrefab; 
    public NotificationPopup popupWindow;     

    [Header("Configurazione Categorie Notifiche")]
    [Tooltip("Personalizza icona, colore dell'anello e colore dell'icona per ciascuna categoria. Default: viola #BC13FE")]
    public List<NotificationCategoryStyle> categoryStyles = new List<NotificationCategoryStyle>();

    [Header("Icone Standard (Legacy Fallback)")]
    public Sprite giftIcon;
    public Sprite moneyIcon;
    public Sprite adsIcon;
    public Sprite probeIcon;
    public Sprite logisticsAlertIcon;
    public Sprite theoryIcon;

    private List<NotificationButtonUI> _activeButtons = new List<NotificationButtonUI>();

    private void Awake()
    {
        Instance = this;
        EnsureCategoryStylesInitialized();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EnsureCategoryStylesInitialized();
    }
#endif

    public void EnsureCategoryStylesInitialized()
    {
        if (categoryStyles == null) categoryStyles = new List<NotificationCategoryStyle>();

        if (probeIcon == null)
            probeIcon = Resources.Load<Sprite>("Icons/satellite") ?? Resources.Load<Sprite>("satellite");

        if (moneyIcon == null)
            moneyIcon = Resources.Load<Sprite>("Icons/flash") ?? Resources.Load<Sprite>("flash");

        if (theoryIcon == null)
            theoryIcon = Resources.Load<Sprite>("Icons/atomic") ?? Resources.Load<Sprite>("atomic");

        if (logisticsAlertIcon == null)
            logisticsAlertIcon = Resources.Load<Sprite>("Icons/Research_Icons/electric-factory") ?? Resources.Load<Sprite>("Icons/prompt");

        if (adsIcon == null)
            adsIcon = Resources.Load<Sprite>("Icons/radio") ?? Resources.Load<Sprite>("radio");

        if (giftIcon == null)
            giftIcon = Resources.Load<Sprite>("Icons/gift") ?? Resources.Load<Sprite>("gift");

        EnsureCategoryStyle(NotificationCategory.ProbeArrival, "Arrivo Sonda", ref probeIcon, "Icons/satellite");
        EnsureCategoryStyle(NotificationCategory.EnergyBonus, "Bonus Energia", ref moneyIcon, "Icons/flash");
        EnsureCategoryStyle(NotificationCategory.PhysicalTheory, "Teoria Fisica", ref theoryIcon, "Icons/atomic");
        EnsureCategoryStyle(NotificationCategory.LogisticsAlert, "Limite Logistico", ref logisticsAlertIcon, "Icons/Research_Icons/electric-factory", "Icons/prompt");
        EnsureCategoryStyle(NotificationCategory.RadioTransmission, "Trasmissione Radio", ref adsIcon, "Icons/radio");
        EnsureCategoryStyle(NotificationCategory.GenericReward, "Ricompensa Generica", ref giftIcon, "Icons/gift");
    }

    private void EnsureCategoryStyle(NotificationCategory category, string name, ref Sprite fallbackField, params string[] resourcePaths)
    {
        NotificationCategoryStyle existing = categoryStyles.Find(s => s.category == category);
        if (existing == null)
        {
            Sprite resolvedIcon = fallbackField;
            if (resolvedIcon == null && resourcePaths != null)
            {
                foreach (var path in resourcePaths)
                {
                    resolvedIcon = Resources.Load<Sprite>(path);
                    if (resolvedIcon != null) break;
                }
            }

            existing = new NotificationCategoryStyle(category, name, resolvedIcon, DEFAULT_PURPLE, DEFAULT_PURPLE);
            categoryStyles.Add(existing);
        }
        else
        {
            if (string.IsNullOrEmpty(existing.categoryName)) existing.categoryName = name;
            if (existing.defaultIcon == null)
            {
                if (fallbackField != null)
                {
                    existing.defaultIcon = fallbackField;
                }
                else if (resourcePaths != null)
                {
                    foreach (var path in resourcePaths)
                    {
                        existing.defaultIcon = Resources.Load<Sprite>(path);
                        if (existing.defaultIcon != null) break;
                    }
                }
            }
        }

        if (fallbackField == null && existing.defaultIcon != null)
        {
            fallbackField = existing.defaultIcon;
        }
    }

    public NotificationCategoryStyle GetCategoryStyle(NotificationCategory category)
    {
        NotificationCategoryStyle style = categoryStyles != null ? categoryStyles.Find(s => s.category == category) : null;
        if (style == null)
        {
            EnsureCategoryStylesInitialized();
            style = categoryStyles != null ? categoryStyles.Find(s => s.category == category) : null;
        }
        return style;
    }

    public Sprite GetCategoryIcon(NotificationCategory category)
    {
        NotificationCategoryStyle style = GetCategoryStyle(category);
        return style != null ? style.defaultIcon : null;
    }

    public void SetCategoryColors(NotificationCategory category, Color ringColor, Color iconColor)
    {
        NotificationCategoryStyle style = GetCategoryStyle(category);
        if (style != null)
        {
            style.ringColor = ringColor;
            style.iconColor = iconColor;
        }
    }

    public void SetCategoryIcon(NotificationCategory category, Sprite icon)
    {
        NotificationCategoryStyle style = GetCategoryStyle(category);
        if (style != null)
        {
            style.defaultIcon = icon;
        }
    }

    private void Start()
    {
        if (popupWindow) popupWindow.Close();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.A))
        {
            SpawnRadioSignalAd();
        }
    }

    public NotificationButtonUI SpawnNotification(NotificationData data)
    {
        if (buttonPrefab == null || notificationContainer == null || data == null) return null;

        if (data.icon == null)
        {
            data.icon = GetCategoryIcon(data.category);
        }

        GameObject newBtnObj = Instantiate(buttonPrefab.gameObject, notificationContainer);
        NotificationButtonUI script = newBtnObj.GetComponent<NotificationButtonUI>();
        script.Setup(data);
        _activeButtons.Add(script);
        return script;
    }

    private void PruneNullButtons()
    {
        for (int i = _activeButtons.Count - 1; i >= 0; i--)
        {
            if (_activeButtons[i] == null)
            {
                _activeButtons.RemoveAt(i);
            }
        }
    }

    public bool HasNotification(string notifId)
    {
        if (string.IsNullOrEmpty(notifId)) return false;

        PruneNullButtons();
        for (int i = 0; i < _activeButtons.Count; i++)
        {
            var btn = _activeButtons[i];
            if (btn.Data != null && btn.Data.id == notifId && !btn.IsExiting)
                return true;
        }

        if (popupWindow != null && popupWindow.IsOpen && popupWindow.CurrentData != null && popupWindow.CurrentData.id == notifId)
            return true;

        return false;
    }

    public void DismissNotification(string notifId)
    {
        if (string.IsNullOrEmpty(notifId)) return;

        PruneNullButtons();
        for (int i = _activeButtons.Count - 1; i >= 0; i--)
        {
            var btn = _activeButtons[i];
            if (btn != null && btn.Data != null && btn.Data.id == notifId)
            {
                btn.Dismiss();
                _activeButtons.RemoveAt(i);
            }
        }

        if (popupWindow != null && popupWindow.IsOpen && popupWindow.CurrentData != null && popupWindow.CurrentData.id == notifId)
        {
            popupWindow.Close();
        }
    }

    public void DismissAllNotificationsByCategory(NotificationCategory category)
    {
        PruneNullButtons();
        for (int i = _activeButtons.Count - 1; i >= 0; i--)
        {
            var btn = _activeButtons[i];
            if (btn != null && btn.Data != null && btn.Data.category == category)
            {
                btn.Dismiss();
                _activeButtons.RemoveAt(i);
            }
        }

        if (popupWindow != null && popupWindow.IsOpen && popupWindow.CurrentData != null && popupWindow.CurrentData.category == category)
        {
            popupWindow.Close();
        }
    }

    public void SpawnLogisticsBottleneckNotification()
    {
        if (HasNotification(LOGISTICS_NOTIFICATION_ID)) return;

        Sprite icon = GetCategoryIcon(NotificationCategory.LogisticsAlert);
        if (icon == null) icon = logisticsAlertIcon ?? giftIcon;

        NotificationData data = new NotificationData(
            "Limite Logistico",
            "La produzione di energia è limitata dalla capacità logistica.\nPotenzia la logistica nel pannello ricerche per aumentare la capacità.",
            icon,
            () =>
            {
                if (ResearchManager.Instance != null)
                {
                    ResearchManager.Instance.OpenMenu();
                }
            },
            false,
            "Ricerche",
            LOGISTICS_NOTIFICATION_ID,
            NotificationCategory.LogisticsAlert
        );

        SpawnNotification(data);
    }

    public void DismissLogisticsBottleneckNotification()
    {
        DismissNotification(LOGISTICS_NOTIFICATION_ID);
    }

    public static string GetTheoryNotificationId(string theoryId) => $"{THEORY_NOTIFICATION_PREFIX}{theoryId}";

    public void SpawnTheoryReadyNotification(PhysicalTheorySO theory)
    {
        if (theory == null) return;

        string notifId = GetTheoryNotificationId(theory.id);
        if (HasNotification(notifId)) return;

        string theoryName = !string.IsNullOrEmpty(theory.theoryName) ? theory.theoryName : theory.id;

        int currentLevel = 0;
        if (DroneManager.Instance != null && DroneManager.Instance.theoryDatabase.TryGetValue(theory.id, out var state))
        {
            currentLevel = state.level;
        }

        string title = currentLevel == 0 ? "Teoria Pronta!" : "Potenziamento Teoria!";
        
        string description = currentLevel == 0
            ? $"Dati scientifici sufficienti per formulare la teoria:\n<b><color=#00FFCC>{theoryName}</color></b>\n\nApri i dettagli per formulare la teoria e attivare i suoi bonus permanenti."
            : $"Dati scientifici sufficienti per potenziare la teoria:\n<b><color=#00FFCC>{theoryName}</color></b> (Liv. {currentLevel + 1})\n\nApri i dettagli per espandere la formulazione teorica.";

        Sprite icon = theory.icon != null ? theory.icon : (GetCategoryIcon(NotificationCategory.PhysicalTheory) ?? probeIcon ?? giftIcon);

        NotificationData data = new NotificationData(
            title,
            description,
            icon,
            () =>
            {
                ArtifactsMenuUI.ShowTheoryDetails(theory);
            },
            false,
            "Dettagli Teoria",
            notifId,
            NotificationCategory.PhysicalTheory
        );

        SpawnNotification(data);
    }

    public void DismissTheoryReadyNotification(string theoryId)
    {
        DismissNotification(GetTheoryNotificationId(theoryId));
    }

    public void OpenPopup(NotificationData data)
    {
        if (popupWindow) popupWindow.Show(data);
    }

    public void TestSpawnGift()
    {
        SpawnNotification(new NotificationData(
            "Free Energy", 
            "A gift from the stars!", 
            GetCategoryIcon(NotificationCategory.EnergyBonus) ?? moneyIcon, 
            () => { GameManager.Instance.AddInstantEmitters(5); }, 
            false,
            "Claim",
            "",
            NotificationCategory.EnergyBonus
        ));
    }
    
    public void SpawnRandomReward()
    {
        SpawnNotification(new NotificationData(
            "Mystery Box", 
            "Contains 100 Energy", 
            GetCategoryIcon(NotificationCategory.GenericReward) ?? giftIcon, 
            () => { GameManager.Instance.AddEnergy(100); }, 
            false,
            "Claim",
            "",
            NotificationCategory.GenericReward
        ));
    }

    public void SpawnRadioSignalAd()
    {
        // --- NUOVO: CONTROLLO IMPOSTAZIONI ---
        // Se le pubblicità sono spente, impediamo la generazione del segnale radio
        if (PlayerPrefs.GetInt("Setting_Ads", 1) == 0)
        {
            return;
        }
        // ------------------------------------

        int iridiumRewardAmount = 2;
        Sprite icon = GetCategoryIcon(NotificationCategory.RadioTransmission) ?? adsIcon;

        SpawnNotification(new NotificationData(
            "Trasmissione Sconosciuta", 
            "Segnale radio di origine terrestre intercettato.\nDecodificare la trasmissione visiva?\n\n<color=#FF00FF>Ricompensa: +" + iridiumRewardAmount + " Iridio Puro</color>", 
            icon, 
            () => {
                if (AdsManager.Instance != null)
                {
                    AdsManager.Instance.ShowRewardedAd(() => 
                    {
                        if (GameManager.Instance != null)
                        {
                            GameManager.Instance.AddPureIridium(iridiumRewardAmount);
                        }
                        
                        if (ShipTerminalController.Instance != null)
                        {
                            ShipTerminalController.Instance.ShowSystemMessage("DECODIFICA COMPLETATA. DATI COMMERCIALI TERRESTRI CONVERTITI IN IRIDIO.");
                        }
                    });
                }
                else
                {
                    Debug.LogError("[NotificationManager] AdsManager non trovato! Assicurati di aver messo il prefab nella scena.");
                }
            }, 
            true,
            "Guarda",
            "",
            NotificationCategory.RadioTransmission
        ));
    }
}