using UnityEngine;
using System;

public enum NotificationCategory
{
    GenericReward = 0,      // Mystery box / ricompensa generica
    ProbeArrival = 1,       // Rientro sonda spaziale al dock
    EnergyBonus = 2,        // Arrivo energia bonus
    PhysicalTheory = 3,     // Teoria fisica pronta o potenziabile
    LogisticsAlert = 4,     // Avviso limite logistico produzione
    [System.Obsolete("Deprecato: il gioco è premium senza pubblicità. Valore mantenuto solo per preservare gli indici serializzati in Unity.")]
    RadioTransmission = 5,  // Ex trasmissione radio con ad reward
    IridiumBonus = 6        // Convoglio straordinario di iridio da settore produttivo
}

// Questa classe definisce "cos'è" una notifica
[Serializable]
public class NotificationData
{
    public string id;               // ID opzionale per identificare la notifica (es: "LOGISTICS_BOTTLENECK")
    public string title;            // Es: "Anomalia Scansionata"
    public string description;      // Es: "Produzione aumentata di 50!"
    public Sprite icon;             // L'icona da mostrare
    public Action onClaimAction;    // La funzione da eseguire quando prendi il premio (codice flessibile)
    public Action onDismissAction;  // Funzione opzionale eseguita se l'utente chiude il popup senza riscuotere
    [System.Obsolete("Deprecato: il gioco è premium senza pubblicità.")]
    public bool isAds;              // Mantenuto solo per retrocompatibilità costruttore
    public string buttonText;       // Testo opzionale per il tasto del popup (default "Claim")
    public NotificationCategory category;
    public Color? customRingColor;
    public Color? customIconColor;

    // Costruttore per creare notifiche velocemente
    public NotificationData(string t, string d, Sprite i, Action action, bool ads = false, string btnText = "", string notifId = "", NotificationCategory cat = NotificationCategory.GenericReward, Color? ringCol = null, Color? iconCol = null, Action dismissAction = null)
    {
        title = t;
        description = d;
        icon = i;
        onClaimAction = action;
        onDismissAction = dismissAction;
#pragma warning disable CS0618
        isAds = ads;
#pragma warning restore CS0618
        buttonText = btnText;
        id = notifId;
        category = cat;
        customRingColor = ringCol;
        customIconColor = iconCol;
    }
}