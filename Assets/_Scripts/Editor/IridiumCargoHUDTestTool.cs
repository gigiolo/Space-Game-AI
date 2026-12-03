#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tool per testare l'indicatore del cargo di iridio in LeftNotificationContainer.
/// </summary>
public static class IridiumCargoHUDTestTool
{
    [MenuItem("Space Game/Test/Verifica Indicatore Cargo in HUD")]
    public static void VerifyIndicatorInHUD()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Play Mode Richiesto", 
                "Avvia la scena in Play Mode per verificare l'indicatore dinamico in LeftNotificationContainer.", 
                "OK");
            return;
        }

        IridiumCargoHUDManager.EnsureInstance();

        var manager = IridiumCargoHUDManager.Instance;
        if (manager == null)
        {
            Debug.LogError("<color=red>[IridiumCargoTest]</color> IridiumCargoHUDManager non trovato!");
            return;
        }

        var indicator = manager.ActiveIndicatorItem;
        if (indicator == null)
        {
            Debug.LogError("<color=red>[IridiumCargoTest]</color> Indicatore non presente in LeftNotificationContainer!");
            return;
        }

        float remaining = indicator.GetNextCargoArrivalTime();
        Debug.Log($"<color=#00FF99>[IridiumCargoTest]</color> Indicatore presente in LeftNotificationContainer! " +
                  $"Icona: {(indicator.iconImage != null && indicator.iconImage.sprite != null ? indicator.iconImage.sprite.name : "N/D")}, " +
                  $"Testo: {(indicator.timerText != null ? indicator.timerText.text : "N/D")}, " +
                  $"Tempo stimato arrivo: {(remaining >= 0 ? $"{remaining:F1}s" : "Nessun cargo pianificato (--:--)")}");
    }

    [MenuItem("Space Game/Test/Test Countdown Cargo in Arrivo (25s)")]
    public static void TestCargoCountdown()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Play Mode Richiesto", 
                "Avvia la scena in Play Mode per lanciare la nave cargo e osservare il countdown nell'indicatore.", 
                "OK");
            return;
        }

        IridiumCargoHUDManager.EnsureInstance();
        CargoShipManager.Instance.DispatchCargo("Colonia Titano", 25);
        Debug.Log("<color=#00FFFF>[IridiumCargoTest]</color> Spedizione avviata da 'Colonia Titano' (25 Iridio). " +
                  "Guarda il LeftNotificationContainer: l'indicatore mostra il conto alla rovescia di 25 secondi fino all'arrivo e scarico!");
    }

    [MenuItem("Space Game/Test/Test Stato Soglia 5 Minuti Cargo")]
    public static void TestCargo5MinThreshold()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Play Mode Richiesto", 
                "Avvia la scena in Play Mode per verificare la soglia dei 5 minuti.", 
                "OK");
            return;
        }

        IridiumCargoHUDManager.EnsureInstance();
        var indicator = IridiumCargoHUDManager.Instance.ActiveIndicatorItem;
        if (indicator != null)
        {
            float rem = indicator.GetNextCargoArrivalTime();
            bool visible = indicator.ShouldBeVisible(rem);
            Debug.Log($"<color=#00FF99>[IridiumCargoTest]</color> Tempo stimato arrivo cargo: {(rem >= 0 ? $"{rem:F1}s ({(int)(rem/60):D2}:{(int)(rem%60):D2})" : "Nessun cargo (-1)")}. " +
                      $"Stato capsula: {(visible ? "<color=green>VISIBILE (<= 05:00)</color>" : "<color=yellow>NASCOSTA (> 05:00 o nessun cargo)</color>")}");
        }
    }
}
#endif
