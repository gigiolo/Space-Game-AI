/* ================================================================
CONTESTO DEL PROGETTO — Aetheris (Unity 6.3)
================================================================
**ISTRUZIONI PER L'AI:**
Questo file è un riferimento rapido sincronizzato con `project_context.md.txt`.
Usalo per comprendere l'architettura attuale, le dipendenze e le convenzioni prima di proporre modifiche.

---

## 1. Obiettivo del Progetto
**Aetheris** (ex *Space Inc.*): videogioco mobile **premium** (Android/iOS, senza pubblicità né acquisti in-app) di tipo **Idle/Clicker** spaziale con atmosfera Zen ispirata a *Interstellar*.

* **Core Loop:**
  1. Produzione di **Energia** tramite **Emettitori** (con tasto ramp-up termodinamico e cooldown).
  2. Throughput reale limitato da **Logistica** (`Min(RawProduction, LogisticsCap) * ThermalEfficiency`) e **Storage** (cap offline).
  3. Spesa in **Ricerche**, navi/droni, esplorazione settori, **Teorie Fisiche** e moduli permanenti della **Stazione Orbitale**.
  4. **Prestigio Soft (Quantum):** accumulo `ScientificNodes` per bonus permanenti.
  5. **Progressione Planetaria:** salto diretto tramite **Wormhole** (~11.9s) tra i 6 pianeti (`Scene_planet1`–`6`).

---

## 2. Tech Stack & Stato Build
* **Engine:** Unity 6.3 (`6000.3.2f1`), URP 17.3.0, Input System 1.17.0, TMP.
* **Matematica:** `BreakInfinity.cs` (`BigDouble` obbligatorio per valute/produzione).
* **Build Settings:** `Scene_planet1.unity`–`Scene_planet6.unity` abilitate (riferimenti 7–21 rimossi).
* **Player Settings:** `productName = Aetheris`, `bundleVersion = 0.1.1`, Android `versionCode = 1` (IL2CPP, ARM64, Min SDK 25), iOS `buildNumber = 1` (iOS 15.0), Portrait fisso, splash Unity disabilitato su `#050505`.
* **Monetizzazione:** premium puro (`com.unity.ads`, `com.unity.purchasing`, `AdsManager`, `IAPManager`, `ShopUI` e `BillingMode.json` rimossi).

---

## 3. Architettura Attuale
* **`GameManager` (Singleton, Persistent):** loop economico, button ramp-up, offline progress, reset planetario/quantistico, evento `OnEconomyUpdated`.
* **`PlanetManager` & `InterplanetaryTransitManager`:** 6 `PlanetData` (`Endiora`, `Pyros-K4`, `HM-9B`, `Thanon-89`, `KI-36`, `Vespera-X2C`) e transito Wormhole diretto in-scene.
* **`ResearchManager`:** 52 ricerche attive in `Assets/Resources/ResearchData/`.
* **`DroneManager`, `SpaceshipManager`, `CargoShipManager`, `OrbitalStationManager`:** 15 settori, 57 teorie fisiche, 3 navi, 4 missioni drone, 20 obiettivi storia, 6 capitoli.
* **`NotificationManager` & `RewardNotificationManager`:** notifiche in-game (bonus energia, convogli iridio, teorie, sonde, limiti logistici). `NotificationCategory.RadioTransmission = 5` e `NotificationData.isAds` sono `[System.Obsolete]` solo per compatibilità di serializzazione.
* **Salvataggio (`SaveData.cs` + `SaveManager.cs`):** JSON leggibile (`savegame.json`) con scrittura atomica (`.tmp` → `.bak` → `main`), `CURRENT_SAVE_VERSION = 2`, migrazione automatica `v0 → v1 → v2` e verifica integrità **SHA-256** (`integrityHash`).

---

## 4. Stato & Priorità Aperte
* [x] Core loop economico, button ramp-up/cooldown, ricerche, teorie, droni, settori, stazione orbitale.
* [x] Rimozione completa Ads/IAP (modello premium).
* [x] Build Settings (scene 1–6) e Player Settings (Portrait fisso, splash `#050505`, `0.1.1`).
* [x] Versioning `SaveData` v2, migrazione automatica e firma SHA-256 con fallback su backup.
* [ ] `companyName` e `applicationIdentifier` definitivi (in attesa del nome studio).
* [ ] Gestione fine campagna / post-endgame dopo `Vespera-X2C`.
* [ ] Tracce musicali dedicate per pianeta e maggiori SFX.
* [ ] Localizzazione (almeno IT/EN), Privacy Policy/Termini, tutorial avanzati.
* [ ] Refactoring graduale delle classi più grandi.

---

## 5. Regole Operative
1. Verifica sempre l'impatto su `SaveData` (versioning/migrazione in `SaveManager.MigrateIfNeeded`) e sui reset in `GameManager`.
2. Usa `BigDouble` per qualsiasi valore economico.
3. Non modificare `RectTransform`, layout, dimensioni o ancoraggi manuali nei prefab UI salvo richiesta esplicita.
4. Non usare `Instantiate` in `Update`; evita `foreach` in `Update`; usa `[SerializeField] private`, `const string` per chiavi e `[Header("...")]`.
5. Esegui i test in `Assets/_Scripts/Editor/Tests/` (inclusa `StabilityTestSuite` Test 01–08) dopo modifiche critiche.

---

## 6. API Cheat Sheet
* `GameManager.Instance`: `CurrentEnergy`, `ScientificNodes`, `PureIridium`, `EffectiveIncomePerSec`, `EmitterCount`, `AddEnergy()`, `TrySpend()`, `SaveGame()`.
* `NotificationManager.Instance`: `SpawnNotification(new NotificationData(title, desc, icon, action))`.
* `PlanetManager.Instance`: `GetCurrentPlanetData()`, `GetNextPlanetData()`, `CalculatePlanetValue()`, `GetPlanetColonizationProgress()`.
* `SaveManager`: `Save(data)`, `Load()`, `DeleteSaveFile()`, `CheckFileIntegrityStatus(path)`, `MigrateIfNeeded(data)`.
* `BigDouble`: `BigDouble.Pow()`, `BigDouble.Log10()`, `NumberFormatter.Format(...)`.
*/
