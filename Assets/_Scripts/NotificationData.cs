using UnityEngine;
using System;

public enum NotificationCategory
{
    GenericReward,      // Mystery box / ricompensa generica
    ProbeArrival,       // Rientro sonda spaziale al dock
    EnergyBonus,        // Arrivo energia bonus
    PhysicalTheory,     // Teoria fisica pronta o potenziabile
    LogisticsAlert,     // Avviso limite logistico produzione
    RadioTransmission   // Trasmissione radio intercettata (ad reward)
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
    public bool isAds;              // Se è true, magari mostri l'icona "Video"
    public string buttonText;       // Testo opzionale per il tasto del popup (default "Claim")
    public NotificationCategory category;
    public Color? customRingColor;
    public Color? customIconColor;

    // Costruttore per creare notifiche velocemente
    public NotificationData(string t, string d, Sprite i, Action action, bool ads = false, string btnText = "", string notifId = "", NotificationCategory cat = NotificationCategory.GenericReward, Color? ringCol = null, Color? iconCol = null)
    {
        title = t;
        description = d;
        icon = i;
        onClaimAction = action;
        isAds = ads;
        buttonText = btnText;
        id = notifId;
        category = cat;
        customRingColor = ringCol;
        customIconColor = iconCol;
    }
}