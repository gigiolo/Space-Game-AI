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

    [MenuItem("Space Game/Test/Invia 3 Navi Cargo Assieme (Formazione)")]
    public static void TestMultipleCargoSimultaneous()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Play Mode Richiesto", 
                "Per testare l'arrivo simultaneo in formazione di 3 navi cargo, avvia prima il gioco premendo Play.", 
                "OK");
            return;
        }

        CargoShipManager.Instance.DispatchCargo("Avamposto Marte", 12);
        CargoShipManager.Instance.DispatchCargo("Colonia Titano", 25);
        CargoShipManager.Instance.DispatchCargo("Stazione Europa", 40);
        Debug.Log("<color=#00FFFF>[Cargo Test]</color> Formazione avviata: 3 navi cargo in arrivo simultaneo sui 3 slot.");
    }

    [MenuItem("Space Game/Test/Invia 4 Navi Cargo (3 Assieme + 1 in Coda)")]
    public static void TestMultipleCargoWithQueue()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Play Mode Richiesto", 
                "Per testare 3 navi simultanee più 1 in coda, avvia prima il gioco premendo Play.", 
                "OK");
            return;
        }

        CargoShipManager.Instance.DispatchCargo("Avamposto Marte", 12);
        CargoShipManager.Instance.DispatchCargo("Colonia Titano", 25);
        CargoShipManager.Instance.DispatchCargo("Stazione Europa", 40);
        CargoShipManager.Instance.DispatchCargo("Base Ganimede", 30);
        Debug.Log("<color=#00FFFF>[Cargo Test]</color> 4 navi cargo registrate: 3 arrivano assieme in formazione, la 4ª parte appena si libera uno slot.");
    }
}
#endif
