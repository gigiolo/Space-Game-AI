// --- File: _Scripts/Editor/CargoShipTestTool.cs ---
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tool per testare istantaneamente l'arrivo, l'hovering, lo scarico a cascata
/// e la ripartenza della nave cargo direttamente dal menu principale di Unity.
/// </summary>
public static class CargoShipTestTool
{
    [MenuItem("Space Game/Test/Invia Nave Cargo di Prova (15 Iridio)")]
    public static void TestSingleCargo()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Play Mode Richiesto", 
                "Per testare la cinematica di volo, l'hovering e lo scarico dell'iridio nel deposito, avvia prima il gioco premendo Play.", 
                "OK");
            return;
        }

        CargoShipManager.Instance.DispatchCargo("Alpha Centauri Prime", 15);
        Debug.Log("<color=#00FFFF>[Cargo Test]</color> Spedizione avviata: Nave Cargo in arrivo da 'Alpha Centauri Prime' con 15 Iridio.");
    }

    [MenuItem("Space Game/Test/Invia 3 Navi Cargo in Coda")]
    public static void TestMultipleCargoQueue()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Play Mode Richiesto", 
                "Per testare la sequenza e la coda di più navi cargo, avvia prima il gioco premendo Play.", 
                "OK");
            return;
        }

        CargoShipManager.Instance.DispatchCargo("Avamposto Marte", 12);
        CargoShipManager.Instance.DispatchCargo("Colonia Titano", 25);
        CargoShipManager.Instance.DispatchCargo("Stazione Europa", 40);
        Debug.Log("<color=#00FFFF>[Cargo Test]</color> Coda avviata: 3 navi cargo registrate. Arriveranno una dopo l'altra senza sovrapporsi.");
    }
}
#endif
