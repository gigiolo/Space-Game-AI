// --- File: _Scripts\TravelEventsHandler.cs ---
using UnityEngine;
using System;

public class TravelEventsHandler : MonoBehaviour
{
    // Usiamo l'ID 100 per differenziarlo da droni (4000) o offline (300)
    private const int TRAVEL_NOTIF_ID = 100;

    private void Start()
    {
        // Appena il giocatore avvia l'app (è online), cancelliamo subito eventuali notifiche pendenti
        CancelTravelNotification();

        // Se la flotta arriva o cambia pianeta mentre il giocatore è dentro al gioco, puliamo la notifica
        if (PlanetManager.Instance != null)
        {
            PlanetManager.Instance.OnPlanetChanged += CancelTravelNotification;
        }
    }

    private void OnDestroy()
    {
        // Pulizia dei riferimenti agli eventi quando l'oggetto viene distrutto
        if (PlanetManager.Instance != null)
        {
            PlanetManager.Instance.OnPlanetChanged -= CancelTravelNotification;
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            // L'app va in background (giocatore offline): programmiamo la notifica per l'orario di arrivo
            ScheduleTravelNotification();
        }
        else 
        {
            // L'app torna attiva in primo piano (giocatore online): cancelliamo la notifica di sistema
            CancelTravelNotification();
        }
    }

    private void OnApplicationQuit()
    {
        // L'app si chiude (giocatore offline): programmiamo la notifica
        ScheduleTravelNotification();
    }

    public void CancelTravelNotification()
    {
        if (LocalNotificationController.Instance != null)
        {
            LocalNotificationController.Instance.CancelNotification(TRAVEL_NOTIF_ID);
        }
    }

    public void ScheduleTravelNotification()
    {
        // Obsoleto: con il salto Wormhole istantaneo non esistono più viaggi a tempo offline.
    }
}