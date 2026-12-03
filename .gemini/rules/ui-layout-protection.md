# Protezione Layout UI Manuali (Space Inc.)

## Regola Critica: Integrità dei Layout UI di TUTTI i Pannelli
Tutti i layout visivi, le coordinate, gli ancoraggi (`RectTransform`), i pivot, i margini e le dimensioni di **tutti i pannelli della UI** (inclusi `SectorDetailPopup`, `HangarPanel/HangarUI`, `DroneResultPopup`, `Research_Panel`, `Spaceship_Panel`, `PlanetStatusPopup`, `BootHandshakeScreen`, `TransitUIManager`, ecc.) sono configurati e rifiniti MANUALMENTE dall'utente all'interno dell'Editor di Unity (Prefab e Scene).

## Direttive Obbligatorie per l'AI:
- **TUTTI i pannelli sono protetti**: Non modificare né rigenerare mai la struttura grafica, i layout dei Canvas o i componenti `RectTransform` di alcun pannello, popup o finestra UI salvo esplicita e inequivocabile richiesta dell'utente.
- **Divieto di Builder Distruttivi**: Non eseguire script Editor di bootstrap o rebuild programmatico (come `HangarUIHierarchyBuilder`, `BootHandshakeScreenSetup`, ecc.) che invocano `PrefabUtility.SaveAsPrefabAsset` su prefab già esistenti.
- **Solo Logica C#**: Quando un task richiede di implementare feature, calcoli o eventi su un pannello, modificare **esclusivamente** gli script di logica C#, mantenendo inalterata la gerarchia dei GameObject e i valori di trasformazione UI.
- **Nessuna forzatura di layout a runtime**: Nei componenti come `SectorDetailPopup.cs` e `DroneResultPopup.cs`, il parametro `autoCenterOnEnable` deve rimanere `false` per preservare il posizionamento manuale impostato nell'Inspector.
