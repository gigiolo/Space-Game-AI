// --- File: _Scripts\_GameBalanceManifesto.cs ---

using UnityEngine;

/// <summary>
/// DOCUMENTO UFFICIALE DI BILANCIAMENTO DEL GIOCO — AETHERIS
/// Queste regole governano la matematica, la progressione, le dipendenze incrociate e il feeling
/// dell'intera economia (Energia, Termodinamica, Ricerche, Stazione Orbitale, Sonde, Colonie,
/// Teorie Fisiche, Pianeti e Prestigio Quantistico).
/// Qualsiasi nuova ricerca, pianeta, teoria, settore, modulo o modifica di tuning deve rispettare
/// tutti i principi, le formule e gli invarianti definiti in questo manifesto.
/// </summary>
public static class GameBalanceManifesto
{
    /*
    ====================================================================================================
    IL MANIFESTO COMPLETO DEL BILANCIAMENTO (AETHERIS)
    ====================================================================================================

    INDICE DELLE SEZIONI
    ----------------------------------------------------------------------------------------------------
    1. Architettura del Pacing & Modello Single-Clock (mainLoopTimeExpectedHours & Scalari Live)
    2. Economia dell'Energia: Produzione Lorda, Logistica e Dualismo Dinamico
    3. Espansione Fisica: Emettitori, Opzione A (Cap non Clampato) e Onboarding
    4. Energy Button, Condensatore e Gestione dell'Input Attivo
    5. Termodinamica della Rete Energetica (Calore, Dissipazione, Auto-Stabilizzazione & Offline)
    6. Albero delle Ricerche: 52 Ricerche su 14 Tier, Curve di Costo e Monotonia all'80%
    7. Progressione Planetaria (P1 -> P6), Planet Value, Wormhole e Requisiti Multipli
    8. Reset Quantistico (Prestigio): Formula Nodi, Rendimenti Decrescenti e Persistenza
    9. Economia dell'Iridio Puro: Faucets, Sinks, Equilibrio Attivo/Passivo e Conversione TB
   10. Sonde, 15 Settori Universali, Condizioni Meteo, Eventi di Volo, Dyson & Wormhole
   11. Teorie Fisiche (57 Asset) & Slot Astrolabio: Formule Asintotiche e Sinergie Endgame
   12. Stazione Orbitale Permanente: 5 Strutture, Costi Ibridi ed Espansione 3D
   13. Stoccaggio, Progressione Offline, Notifiche Premio, Obiettivi e Flotta Legacy
   14. Workflow Operativo, Fonti di Verita', Simulazione e Checklist di Verifica


    ====================================================================================================
    1. ARCHITETTURA DEL PACING & MODELLO SINGLE-CLOCK
    ====================================================================================================
    - Principio del Single-Clock (`GameManager.mainLoopTimeExpectedHours`):
      * La baseline della campagna lineare P1 -> P6 e' fissata a `BASELINE_MAIN_LOOP_HOURS = 6.0f`.
      * `MainLoopTempoScale = 6.0f / max(0.25f, mainLoopTimeExpectedHours)` scala le velocita' temporali.
      * `MainLoopDurationScale = max(0.25f, mainLoopTimeExpectedHours) / 6.0f` scala le durate.

    - Regola di Proporzionalita' Pura (Cosa DEVE scalare vs Cosa NON deve mai scalare):
      * SCALANO CON `MainLoopTempoScale` (o inverso `MainLoopDurationScale`):
        1. `RawPassiveProduction` (produzione lorda/s)
        2. `LogisticsCap` (`_baseLogisticsCap * MainLoopTempoScale`)
        3. `EmitterAutoGrowthSpeed` (crescita emitter/s)
        4. `GetEffectiveProbeDurationMultiplier()` (`* MainLoopDurationScale`, durata voli sonde)
        5. `UpdateColonies` / `ProcessOfflineColonies` / `GetTotalPassiveIridiumPerHour()` (ritmo spedizioni colonie)
      * DEVONO RESTARE RIGOROSAMENTE INVARIANTI rispetto a `mainLoopTimeExpectedHours`:
        1. Tutti i costi di Ricerche, Moduli Stazione, Navi e Settori (Energia e Iridio)
        2. Il rapporto di saturazione `RawPassiveProduction / LogisticsCap`
        3. `NominalStableIncomePerSec = Min(RawPassiveProduction, LogisticsCap) / MainLoopTempoScale`
        4. `PlanetManager.CalculatePlanetValue()` e `PlanetData.GetRequiredPlanetValue()`
        5. La resa discreta per singolo evento (singolo asteroide, singolo drop di scansione, singolo carico)
      * Invariante di Verifica: impostare `3.0h` deve dimezzare (~0.5x) la durata simulata totale della
        campagna rispetto a `6.0h`; impostare `12.0h` deve raddoppiarla (~2.0x), senza cambiare Tier raggiunti
        ne' picchi di saturazione logistica.

    - Scalari Globali di Tuning Rapido (`GameManager` Inspector):
      * `globalResearchCostMultiplier`: scala linearmente i costi ricerca (mantenere 1.0 in release).
      * `globalResearchGrowthRateMultiplier`: scala solo il delta netto `(costFactor - 1.0)`, mai la base.
      * `globalProbeDurationMultiplier`, `globalProbeCostMultiplier`, `globalIridiumYieldMultiplier`,
        `globalPlanetRequirementMultiplier`, `globalEnergyProductionMultiplier`: devono restare a `1.0f`
        nei preset di produzione; usarli solo per diagnostica e test di sensibilita'.

    - Profili di Riferimento per la Validazione (`GameSimulationTool`):
      1. `AveragePlayer` @ `6.0h`: deve completare P1 -> P6 in una finestra equilibrata (~5.5h - 8.2h
         equivalenti), raggiungendo il Tier 14 su P6 e attraversando tensione logistica significativa (>= 50%
         di saturazione su almeno 3 pianeti su 6).
      2. `OptimisticStation` @ `6.0h`: investe prima in Stazione e Teorie e deve completare P1 -> P6 piu'
         velocemente di `AveragePlayer`, senza rompere la curva o saltare interi pianeti in pochi secondi.
      3. `PureZeroBonus` @ `6.0h`: giocatore senza Stazione Orbitale, senza Teorie Fisiche e senza Energy Button.
         NON deve poter completare P6 con le sole ricerche energetiche: deve incontrare un muro naturale
         che renda Stazione e Teorie componenti strutturali e non opzionali.


    ====================================================================================================
    2. ECONOMIA DELL'ENERGIA: PRODUZIONE LORDA, LOGISTICA E DUALISMO DINAMICO
    ====================================================================================================
    - Formule Canoniche (`GameManager.cs`):
      * `RawPassiveProduction = (EmitterCount * 0.01) * ResearchMultiplier * EarningsBonus * planetMultiplier
                              * (1 + theoryGlobalIncome) * stationEnergyMult * energyScalar * MainLoopTempoScale`
        dove `stationEnergyMult = labMultiplier * GetOrbitalRingMultiplier()`.
      * `LogisticsCap = (initialLogisticsCap (0.07) + LogisticsLevel*5 + LogisticsResearchBonus)
                      * LogisticsMultiplier * planetMultiplier * (1 + theoryLogisticsCap)
                      * GetOrbitalRingMultiplier() * MainLoopTempoScale`.
      * `EffectiveLogisticsCap = LogisticsCap * CurrentEnergyMultiplier` (l'Energy Button overclocka anche
        la banda logistica mentre e' premuto, evitando che il tap diventi inutile a rete satura!).
      * `EffectiveIncomePerSec = Min(RawPassiveProduction * CurrentEnergyMultiplier, EffectiveLogisticsCap) * ThermalEfficiency`.
      * `EffectiveStableIncomePerSec = Min(RawPassiveProduction, LogisticsCap) * ThermalEfficiency`.

    - Regole del Dualismo Produzione / Logistica:
      * Regola dell'Equilibrio Dinamico (80% - 120%): nello stesso Tier, le ricerche di Produzione e Logistica
        devono essere tarate affinche' `RawPassiveProduction / LogisticsCap` oscilli attorno all'80%-120%.
      * Corollario di Compensazione: poiche' la produzione cresce anche con `EmitterCount`, i bonus delle
        ricerche Logistiche e delle Teorie Logistiche devono essere leggermente superiori a quelli di
        Produzione (es. `Theory_Logistic` x6..x8000 vs `Theory_Income` x5..x5000).
      * Regola della Tensione Breve (Max 10 Minuti): eventuali fasi di collo di bottiglia (>100% saturazione)
        devono risolversi comprando Logistica del Tier corrente entro ~10 minuti di gioco attivo.
      * Regola del Tappo Iniziale (Onboarding): `initialLogisticsCap = 0.07 J/s` (con 1 ricerca logistica
        additiva gia' nel Tier 1, `03c_res_t1_log`, `+0.50/livello`, compensata in Tier 3 da `09_res_t3_prod`
        `+11%/livello` e `10_res_t3_log` `+95%/livello`) fa si' che i primi 5 Emettitori (`0.0725-0.095 J/s`)
        collisionino naturalmente con il cap logistico all'ingresso di `obj_logistics_1`, senza blocchi ciechi
        ne' margine morto, completando Endiora (`obj_planet_2`) in `~8-12 minuti` attivi.
      * Regola della Gravita' Universale: `planetMultiplier` (`1, 4, 12, 40, 150, 550`) e `OrbitalRingMultiplier`
        DEVONO moltiplicare sia la Produzione sia la Logistica insieme; in caso contrario ogni salto planetario
        o segmento dell'Anello scatenerebbe un surriscaldamento immediato e ingestibile.


    ====================================================================================================
    3. ESPANSIONE FISICA: EMETTITORI, OPZIONE A E ONBOARDING
    ====================================================================================================
    - Regola di Crescita Additiva delle Ricerche Cap:
      * Le ricerche `EmitterMaxCap` devono crescere esclusivamente in modo additivo (`+2` fino a `+250` per
        livello) per prevenire esplosioni combinatorie con `PlanetValue = NominalIncome * EmitterCap`.

    - Regola Opzione A (Assenza di Clamp Planetario sul Cap):
      * `EmitterCap = Round((1 + EmitterCapResearchBonus) * (1 + theoryEmitterCap))`.
      * `EmitterCap` NON deve essere limitato da `PlanetData.maxPlanetaryCapacity`. Ogni ricerca Cap
        (fino al Tier 14) e le Teorie `EmitterCap` devono sempre produrre un aumento reale del tetto,
        eliminando qualsiasi "ricerca trappola" a rendimento zero.
      * `PlanetData.maxPlanetaryCapacity` resta un parametro visivo/descrittivo dei biomi e non deve
        troncare la progressione economica.

    - Stato Iniziale e Pacing Auto-Costruzione:
      * Pianeta 1 (`Endiora`): parte a `0` Emitter; il primo tap sull'Energy Button crea il 1° Emitter e avvia
        l'auto-crescita (`GetInitialEmitterCountForPlanet(0) == 0`).
      * Pianeti 2..6: partono direttamente con `1` Emitter attivo (`GetInitialEmitterCountForPlanet(idx) == 1`).
      * `EmitterAutoGrowthSpeed = (BaseAutoGrowthSpeed (0.5) + EmitterSpeedResearchBonus) * (1 + theoryEmitterGrowth) * MainLoopTempoScale`.
      * Target di pacing: la velocita' di auto-generazione deve saturare il cap tipico del Tier corrente in
        15-30 minuti di gioco attivo (o circa il doppio offline), premiando le ricerche `EmitterProductionSpeed`.


    ====================================================================================================
    4. ENERGY BUTTON, CONDENSATORE E GESTIONE INPUT ATTIVO
    ====================================================================================================
    - Curva a 3 Fasi della Pressione Continua (`GameManager`):
      1. `SafeZone` (`0s .. 7.0s`): moltiplicatore sale con curva quadratica ease-out (`1 - (1 - p)^2`) da
         `1.0x` a `SafeZoneMaxMultiplier = (3.0 + ClickPowerResearchBonus) * (1 + theoryTapEfficiency)`,
         rendendo ben percettibile la salita gia' nei primi `1.5s .. 3.0s` (Step 5 FTUE richiede `3.0s`
         continui reali). Genera `0` calore e scarica progressivamente il condensatore blu (`1.0 -> 0.0`).
      2. `Overdrive` (`7.0s .. 9.0s`): sale ancora di `+15%` (`EffectiveOverdriveMaxMultiplier`) a calore `0`.
      3. `Thermal Hazard` (`9.0s .. 15.0s` cutoff): mantiene il picco massimo ma inietta calore cubico
         `0.38 * clamp01((t - 9.0) / 4.0)^3 * (1 / (1 + theoryTapEfficiency))`.
      * Al rilascio dopo `> 9.0s`, applica inerzia termica (`0.35` del calore residuo per `2.0s`), poi
        ramp-down (`7.0s`) e ricarica condensatore (`7.0s`).

    - Vincoli di Bilanciamento ClickPower:
      * Le ricerche `ClickPower` (T1, T4, T9, T12) devono mantenere `3.0 + sum(ClickPower)` nella fascia
        `6.0x .. 8.5x` (~`7.5x` prima delle Teorie `TapEfficiency`).
      * Il pulsante deve restare uno strumento tattico di accelerazione attiva (sprint/picchi), non un
        sostituto obbligatorio dell'idle ne' un clicker frenetico da tap singolo.


    ====================================================================================================
    5. TERMODINAMICA DELLA RETE ENERGETICA (Q_in vs Q_out)
    ====================================================================================================
    - Variabili e Costanti (`GameManager`):
      * Temperatura `T ∈ [0.0, 1.0]`; `ThermalEfficiency = Lerp(1.0, minThermalEfficiency (0.05), T)`.
      * `overloadRatio = Min(5.0, (RawPassiveProduction / LogisticsCap) - 1.0)` quando `Raw > LogisticsCap`.
      * `qPassiveIn = overloadRatio * bottleneckHeatCoefficient (0.0040) * ThermalEfficiency`.
      * `qIn = qPassiveIn + qButtonHeat + buttonThermalInertia`.
      * `qOut = (baseNaturalDissipation (0.0020) + CoolingResearchBonus + StationCoolingBonus + condenserCooling)
              * (1 + theoryCoolingDissipation)`.

    - Invariante Anti-Thermal-Lock:
      * `qPassiveIn` DEVE essere moltiplicato per `ThermalEfficiency`. In questo modo, se la temperatura
        sale verso `1.0`, il calore generato dal sovraccarico scende fino al 5%, impedendo il meltdown
        irreversibile e permettendo a `qOut` di raffreddare la rete o stabilizzarla in equilibrio dinamico.

    - Regole di Calibrazione Raffreddamento:
      * Le ricerche additive `CoolingCapacity` vanno distribuite lungo la campagna (attualmente 5 ricerche
        ai Tier `1, 3, 6, 8, 11`).
      * `mod_condenser` aggiunge `+0.0005/s` per livello (fino a `+0.0025/s` a Lv.5, piu' del doppio della
        dissipazione naturale base).
      * `Theory_Cooling_01` moltiplica l'intera `qOut` (`+50% / +100% / +150%`), rendendola decisiva per
        chi spinge il pulsante o tollera lievi sovraccarichi logistici.
      * Offline Thermal Safety: a gioco chiuso l'overload e' limitato (`Min(3.0, ...)`) e la temperatura
        massima raggiungibile offline e' cappata a `0.80f` (nessun meltdown punitivo al rientro).


    ====================================================================================================
    6. ALBERO DELLE RICERCHE: 52 RICERCHE, 14 TIER E MONOTONIA ALL'80%
    ====================================================================================================
    - Regola del Numero dei Click & Micro-Ricompense:
      * A parita' di impatto finale, preferire ricerche con piu' livelli (`maxLevel = 25..54`) rispetto a
        upgrade monolivello, cosi' il giocatore riceve micro-ricompense continue.
      * Le ricerche `isExponentialBonus = true` (crescita `bonusValue^level`) sono riservate a traguardi
        strategici rari: Sinergie Ibride (`ProductionAndLogistics` a T2, T5, T8, T11, T13) e Tier Milestone
        (T10, T14), restando intorno al ~10-15% del catalogo.

    - Regola di Monotonia Stretta all'80% (Anti-Fisarmonica):
      * Per OGNI Tier `T ∈ [2..14]`, devono valere contemporaneamente due disuguaglianze verificabili via
        `GameSimulationTool.CheckTierMonotonicity`:
        1. `min(baseCost[T]) > min(baseCost[T-1])`
        2. `min(baseCost[T]) >= max(cost(r, floor(0.8 * maxLevel)) per r in T-1)`
      * Nessun Tier (inclusi i Milestone T5, T10, T14) puo' partire con un costo inferiore all'80% del
        Tier precedente: e' severamente vietato creare "fisarmoniche" o crolli di costo tra Tier.

    - Regola del "Muro Morbido" & Cost Factor:
      * Gli ultimi livelli (`80%..100%`) di un Tier devono risultare sconvenienti rispetto all'inizio del
        Tier successivo (`costFactor` tipici `1.13..1.30` per ricerche lunghe, `1.50..2.15` per Cap/Cooling/Click,
        `2.40..3.20` per Milestone da 5 livelli).

    - Sblocco dei Tier (`ResearchManager.tierRequirements`):
      * I `requiredTotalUpgrades` per i Tier `2..14` (`42, 98, 170, 240, 290, 355, 465, 520, 610, 645,
        700, 775, 815`) devono essere strettamente crescenti e sempre INFERIORI alla somma dei `maxLevel`
        dei Tier `1..T-1`, garantendo che nessun Tier risulti mai matematicamente irraggiungibile.
      * La soglia Tier 2 a `42` upgrade permette un onboarding fluido su Endiora (`~8-12 minuti` attivi
        fino a `obj_planet_2`), con `Sector_U_T1_01` mirato (`3-4` drop, peso `70` sulla teoria starter)
        per evitare stalli RNG su `obj_theory_equip`.


    ====================================================================================================
    7. PROGRESSIONE PLANETARIA (P1 -> P6), PLANET VALUE E WORMHOLE
    ====================================================================================================
    - Calcolo del Valore Pianeta (`PlanetManager.CalculatePlanetValue`):
      * `PlanetValue = NominalStableIncomePerSec * EmitterCap * balanceFactor`
      * `GetRequiredPlanetValue()` applica lo sconto asintotico della teoria `SpacecraftAndTravelDiscount`:
        `effectiveReq = requiredPlanetValue / (1 + theoryTravelDiscount) * globalPlanetRequirementMultiplier`.
      * Nota critica: `PlanetValue` usa `NominalStableIncomePerSec` (non `RawPassiveProduction` ne' `ThermalEfficiency`),
        quindi investire sia in Logistica sia in `EmitterCap` contribuisce direttamente al salto planetario.

    - Scala Geometrica dei 6 Pianeti (`Assets/Resources/Planets/`):
      * P1 `Endiora`:    req `1e3`  | `productionMultiplier = 1`
      * P2 `Pyros-K4`:   req `1e8`  | `productionMultiplier = 4`
      * P3 `HM-9B`:      req `3e15` | `productionMultiplier = 12`
      * P4 `Thanon-89`:  req `1e24` | `productionMultiplier = 40`
      * P5 `KI-36`:      req `3e32` | `productionMultiplier = 150`
      * P6 `Vespera-X2C`:req `1e40` | `productionMultiplier = 550`
      * Regola di Ripartizione 40% / 30% / 30% della Forza di Progressione (verso `P6 / Vespera-X2C` a `1e40`):
        Misurata in ordini di grandezza (`log10`) del contributo moltiplicativo verso `PlanetValue / RequiredPlanetValue`
        lungo il ramo effettivamente attivo di `Min(RawPassive, LogisticsCap)`
        (tolto il baseline del pianeta `initialLogisticsCap * planetMultiplier = 38.5 -> ~1.59 log10`, restano `~38.41` ordini di grandezza):
        - **40% Ricerche** (52 ricerche, T1-T14): `~15.36 log10` (`((0.07 + LogAdd)/0.07) * ResearchLogMult * (1 + CapBonus)`)
        - **30% Stazione Spaziale** (`orbital_ring` 40 stadi + moduli permanenti): `~11.57 log10` (`~3.68e11x`)
        - **30% Artefatti / Teorie Fisiche** (57 teorie, 5 slot Astrolabio): `~11.55 log10` (`(1 + theoryLog) * (1 + theoryCap) * (1 + theoryTravelDiscount)`)
      * Regola di Continuita': il salto tra pianeti adiacenti non deve creare muri anomali (es. ~1e5 tra P1-P2
        per onboarding fluido, poi passo regolare di ~1e7.5..1e8.5 tra P2..P6 combinato a `productionMultiplier` x3..x4
        e all'incremento esponenziale dell'Anello Orbitale + Teorie).
      * `travelDistance` (`200, 500, 1500, 5000, 15000, 50000`) deve restare monotona crescente per coerenza
        narrativa; il salto avviene tramite Wormhole in-scene (~11.9s totali).

    - Requisiti Multipli per Attivare il Wormhole (`PlanetManager.IsPreparationComplete`):
      1. `PlanetValue >= GetRequiredPlanetValue()`
      2. Su P1 (`index == 0`): almeno 1 segmento dell'Anello Orbitale costruito (`orbital_ring >= 1`), cosi'
         il giocatore scopre la Stazione Orbitale prima del primo salto.
      3. Da P3 a P6 (`index >= 2`): almeno 1 settore completamente esplorato (`isCompleted`) nel Tier
         corrispondente (`P3 -> T3`, `P4 -> T4`, `P5 -> T5`, `P6 -> T5`), legando l'avanzamento planetario
         all'esplorazione delle sonde. P1 e P2 restano onboarding morbidi (`requiredTier == 0`).

    - Cosa Resetta al Cambio Pianeta (`PerformPlanetChangeReset`):
      * Azzera: `CurrentEnergy`, `LifetimeEarnings`, ricerche energetiche, temperatura, `EmitterCount` (riparte a 1).
      * Preserva: `PureIridium`, `ScientificNodes`, `TotalLifetimeEarnings`, Stazione Orbitale 3D, Settori/Colonie,
        Teorie Fisiche e slot attivi, Flotta.


    ====================================================================================================
    8. RESET QUANTISTICO (PRESTIGIO): FORMULA NODI, RENDIMENTI DECRESCENTI E PERSISTENZA
    ====================================================================================================
    - Formula dei Nodi Quantistici (`GameManager.CalculatePotentialNodes`):
      * `PotentialNodes = Floor( ((LifetimeEarnings / prestigeDivisor) ^ prestigePower) * (1 + theoryScientificNodesGain) )`
      * Parametri attuali: `prestigeDivisor = 1e6`, `prestigePower = 0.15`, `nodesBonusPerUnit = 0.50` (+50%/nodo).
      * `EarningsBonus = 1 + (ScientificNodes * 0.50)`.

    - Regole di Bilanciamento del Prestigio:
      * VINCOLO DI SCOPE (SOLO POST-ENDGAME): la progressione da P1 fino alla fine di P6 (`Vespera-X2C`)
        NON deve mai richiedere ne' incentivare il Reset Quantistico (`ScientificNodes = 0` per tutta la
        prima campagna). Il Reset Quantistico e' una meccanica esclusivamente di endgame/post-endgame
        ancora da progettare e bilanciare.
      * Gate Runtime Attivo: `GameManager.IsQuantumResetUnlocked()` delega a
        `PlanetManager.IsEndgameReached()` (ultimo pianeta, soglia `PlanetValue` e requisito settore
        soddisfatti). `PerformQuantumReset()`, `QuantumResetUI` e `UIManager` bloccano il reset prima
        della fine di P6. Le 4 teorie `Theory_Scientific_Nodes_01..04` restano negli asset per il futuro
        post-endgame ma sono rimosse dai pool di drop T1..T5 per non diluire i drop della prima campagna.
      * In fase di progettazione dell'endgame andranno rivisti `prestigeDivisor` (`1e6`), `prestigePower`
        (`0.15`), l'eventuale estensione di `EarningsBonus` alla `LogisticsCap` e la reintroduzione di
        `Theory_Scientific_Nodes_01..04`.
      * Attenzione alla Base di Calcolo: `CalculatePotentialNodes()` legge `LifetimeEarnings` del pianeta
        corrente (non `TotalLifetimeEarnings`). Ogni modifica a `prestigeDivisor` o `prestigePower` va
        verificata rispetto all'ordine di grandezza dell'energia accumulata su P3 (`~1e10..1e13`), P4 (`~1e15..1e18`),
        P5 (`~1e20..1e24`) e P6 (`~1e25..1e30`).
      * Rendimenti Decrescenti Severi (`power = 0.15`): restare bloccati sul muro di un pianeta deve rendere
        molto meno che eseguire il Reset Quantistico o avanzare di pianeta.
      * Invariante di Persistenza al Reset Quantistico (`ExecuteResetAndLoad`):
        - AZZERA: Pianeta (torna a P1), Energia, `LifetimeEarnings`, Emitter (0), Ricerche, navi pagate in Energia.
        - PRESERVA SEMPRE: `ScientificNodes`, `PureIridium`, navi in `PureIridium`, Stazione Orbitale 3D e
          cantieri attivi (`orbital_ring`, `probe_dock`, `mod_vault`, `mod_condenser`, `mod_astrolabe`),
          Teorie Fisiche scoperte/livelli, Settori e Colonie attive.


    ====================================================================================================
    9. ECONOMIA DELL'IRIDIO PURO: FAUCETS, SINKS, ATTIVO VS PASSIVO
    ====================================================================================================
    - Principio Guida (Identita' Zen/Idle):
      * Il gioco attivo (asteroidi, convogli) deve accelerare l'Iridio (tipicamente 2x-4x rispetto al puro
        idle), ma MAI annichilire il sistema passivo di sonde e colonie (evitare rapporti degeneri 50:1).
      * Ogni Iridio speso in `Sinks` deve garantire un ritorno tangibile e mai no-op.

    - Mappa Completa dei FAUCETS (Entrate Iridio):
      1. Asteroidi Planetari (`AsteroidManager` + `AsteroidEvent`):
         - Sbloccati solo dopo `mod_vault >= 1` e fine tutorial.
         - Spawn `10..30s / (1 + theoryAsteroidFreq)`; resa `Random(2..10) * (1 + theoryAsteroidReward) * vaultMult * globalIri`.
      2. Esplorazione Sonde (`DroneManager`):
         - `Random(minIri..maxIri) * condIriMult * eventIriMult * vaultMult * globalIri * (1 + theoryProbeReward)`.
         - Nei 15 settori universali cresce monotonicamente da `4-6` (T1_01) fino a `6000-9000` (T5_03).
      3. Colonie & Spedizioni Periodiche (`DroneManager.UpdateColonies` / `ProcessOfflineColonies`):
         - Ogni settore colonizzato invia un carico ogni `10 min` (`colonyShipmentIntervalMinutes`, scalato da
           `MainLoopTempoScale`): da `5` Iri/10m (`30/h` in T1_01) a `6000` Iri/10m (`36.000/h` in T5_03),
           moltiplicati per `vaultMult` (`1.0x..2.25x`). Funziona sia online sia offline!
      4. Convogli Bonus Straordinari (`RewardNotificationManager`):
         - Ogni `240..420s` attivi (con `mod_vault >= 1` e >= 1 colonia attiva):
           `colonyShipmentAmount * Random(0.75..1.25) * scenarioMult (0.9..1.25) * vaultMult * globalIri`.
      5. Conversione Dati Teorie Maxate (`ArtifactsMenuUI.ConvertTheoryDataToIridium`):
         - I TB in eccesso su Teorie a Lv.3 si convertono in Iridio: `1` (Base), `3` (Avanzata),
           `5` (Rivoluzionaria), `10` (Unificata) Iridio per TB.
      6. Obiettivi Storia (`Story_Objectives`): ricompense one-shot di avvio per guidare il giocatore su Vault e Sonde.

    - Mappa Completa dei SINKS (Uscite Iridio — Campagna P1..P6 6-8h):
      1. `orbital_ring` (stadi 2..40, tutti attivi nella campagna 6-8h):
         - Mk I (stadi 2..8, P1-P2): `370` Iri | Mk II (9..16, P3): `4.200` Iri | Mk III (17..24, P4): `18.600` Iri
         - Mk IV (25..32, P5): `70.700` Iri | Mk V (33..40, P6 Endgame): `381.000` Iri (Totale P1..P6: `474.870` Iri).
      2. Moduli & Dock Stazione (Livelli 2..5 / 2..3):
         - `probe_dock`: `75 + 350 = 425` Iri.
         - `mod_vault`: `50 + 150 + 450 + 1200 = 1.850` Iri.
         - `mod_condenser`: `60 + 180 + 500 + 1500 = 2.240` Iri.
         - `mod_astrolabe`: `80 + 220 + 600 + 1600 = 2.500` Iri.
      3. Colonizzazione dei 15 Settori (`colonizationIridiumCost * requiredColonizationProbes`):
         - Da `5 * 2 = 10` Iri (`T1_01`) fino a `1000 * 6 = 6000` Iri (`T5_03`).
      4. Upgrade delle 57 Teorie Fisiche (`baseIridiumCost * (currentLevel + 1)` su 3 livelli):
         - Base: `5+10+15 = 30` Iri | Avanzata: `90` | Rivoluzionaria: `240` | Unificata: `900`.
      5. `Spaceship_3` (Legacy): `1000 * 1.30^k` su 8 livelli (`~23.858` Iri) — vedi Sezione 13.

    - Regola di Ritorno Economico (ROI):
      * Un potenziamento in Iridio (Vault, Colonia, Teoria `ProbeReward`) deve ripagarsi in un arco
        ragionevole rispetto al Tier in cui si sblocca; i costi dei moduli permanenti (`mod_vault`, `mod_astrolabe`,
        `probe_dock`) devono restare accessibili durante P1-P3 per non paralizzare l'accesso a Sonde e Teorie.


    ====================================================================================================
    10. SONDE, 15 SETTORI UNIVERSALI, CONDIZIONI METEO, EVENTI & WORMHOLE
    ====================================================================================================
    - Struttura dei Settori (`Assets/Resources/Sectors/Universal/`, 15 Settori su 5 Tier):
      * I settori sono universali e persistenti attraverso i pianeti (`Sector_U_T1_01..T5_03`).
      * Regola di Sblocco Tier Settori (`DroneManager.IsTierUnlocked`): Tier 1 sempre aperto; ogni Tier `N`
        richiede il completamento di almeno l'`80%` (`completedCount * 5 >= totalCount * 4`) di tutti i Tier `1..N-1`.
      * Regola di Monotonia Settori (`Test10`): `maxIridiumPerScan` e `colonyShipmentIridiumAmount` devono
        crescere strettamente in modo monotono da `T1_01` a `T5_03`, premiando sempre l'avanzamento di Tier.

    - Formula Durata Volo (Snapshot al Lancio):
      * `duration = Max(1s, durationSeconds * condDurMult * stationDurMult * wormholeMult * globalProbeDur * MainLoopDurationScale * (1 / (1 + theoryProbeDuration)) * eventDurMult)`
      * `stationDurMult` (`probe_dock`): `-5%` (Lv.1), `-10%` (Lv.2), `-15%` (Lv.3).
      * `wormholeMult`: `0.25x` (`-75%` durata) su settori `tierDistanceLevel >= 4 || distanceLightYears >= 9.0f`
        quando almeno un settore `RemoteStar` (es. `Sector_U_T4_03`, `5` sonde colonizzazione) e' colonizzato.
      * `theoryProbeDuration`: snapshottato nell'`ActiveDrone` al momento del lancio; cambiare teoria mentre
        la sonda e' in volo non deve alterare retroattivamente i voli gia' partiti.

    - Condizioni Meteo & Eventi di Volo:
      * `SectorConditionManager`: rotazione deterministica UTC ogni `45 minuti` su 5 condizioni
        (`Nominal`, `CleanCorridor` `0.75x` dur, `MagneticResonance` `0.9x` dur / `1.15x` iri / `2x` scan,
        `MicrometeoriteCloud` `1.3x` dur / `1.6x` iri, `SolarStorm` `1.25x` dur / `1.4x` iri).
      * `ProbeFlightEvents`: `30%` di probabilita' al lancio (pesi configurati sugli asset). Non introdurre
        eventi puramente punitivi privi di compensazione o con probabilita' tale da falsare i tempi medi.

    - Ricompensa Singolarita' & Dati Teorie:
      * Settori `Singularity` (`T5_01`, `T5_03`) erogano anche Energia da dilatazione temporale
        (`EffectiveStableIncomePerSec * timeDilationSimulatedHours * 3600`).
      * Copertura Dati (`Test10`): `minDataDrops >= 2` per settore; l'unione dei `theoryPool` dei 15 settori
        deve coprire il `100%` delle `57` teorie senza orfani.
      * Budget TB: una teoria richiede `18` TB (Base), `30` TB (Avanzata), `48` TB (Rivoluzionaria), `72` TB
        (Unificata) per arrivare a Lv.3 (`baseDataRequired * (1 + 2 + 3) = 6 * baseDataRequired`). Calibrare
        `dropWeight`, `minDataDrops..maxDataDrops` e missioni `DroneMissionType.Research` affinche' le teorie
        chiave possano raggiungere Lv.2-3 entro la finestra del proprio Tier.


    ====================================================================================================
    11. TEORIE FISICHE (57 ASSET) & SLOT ASTROLABIO (0..5)
    ====================================================================================================
    - Regola degli Slot Astrolabio (`mod_astrolabe` Lv. 0..5):
      * Gli slot Teorie Fisiche attive vanno da `0` (Astrolabio non costruito) a `5` (Astrolabio Lv.5),
        corrispondenti 1:1 al livello di `mod_astrolabe`.
      * Qualsiasi riduzione di slot (es. reset) deve invocare `SanitizeActiveTheories()` per impedire
        bonus fantasma di teorie oltre il limite sbloccato.

    - Regola delle Formule Asintotiche (DIVIETO DI CLAMP LINEARE):
      * Per tutti i bonus di riduzione costi, tempi o calore (`ResearchCostDiscount`, `DroneCostDiscount`,
        `SpacecraftAndTravelDiscount`, `ProbeDuration`, `TapEfficiency`), e' VIETATA la sottrazione lineare
        con clamp (es. `1 - Clamp(bonus, 0, 0.99)`), che rende inutili i livelli alti e i Tier 3-4.
      * Usare SEMPRE la formula iperbolica/asintotica:
        `valoreEffettivo = valoreBase / (1.0 + bonusTeoria)`
        dove un bonus di `+1.0` dimezza, `+3.0` riduce a `1/4`, `+199.0` riduce a `1/200`, `+400.0` riduce a `1/401`,
        garantendo utilita' marginale positiva fino a Unificata Lv.3.

    - Copertura Completa delle Categorie & Sinergia Endgame:
      * Ogni `TheoryBonusType` attivo nel gameplay deve avere una scala completa su 4 rarita' (Base, Avanzata,
        Rivoluzionaria, Unificata — eccezione `CoolingDissipationBonus` con 1 teoria Base dedicata).
      * Nota: `TheoryBonusType.StorageCapacity` non ha asset attivi (sostituito da `OfflineProduction` + `mod_condenser`).
      * Benchmark Endgame (`Test09` & `Test13`): una build 5-slot Unificata (`Income_04 + Logistic_04 + Emitter_Cap_04 +
        Spacecraft_Discount_04 + Research_cost_discount_04` a Lv.3) genera un impatto diretto `>= 5e8` (oltre `~1e13` al cap Unificato)
        su `PlanetValue / RequiredPlanetValue` e `>= 500x` sconto ricerche (`~4000x` a Lv.3); nel profilo medio `AveragePlayer` a fine P6,
        le Teorie contribuiscono per il `30%` (`~11.55 log10`) della forza di progressione complessiva.


    ====================================================================================================
    12. STAZIONE ORBITALE PERMANENTE: 5 STRUTTURE & ANELLO 40 STADI
    ====================================================================================================
    - Principio di Permanenza:
      * Tutte le costruzioni della Stazione Orbitale sopravvivono al Cambio Pianeta e al Reset Quantistico.
      * I cantieri usano tempi unificati (`useUnifiedConstructionTimes = true`, `10s` default); l'accelerazione
        a pagamento con Iridio e' deprecata/disabilitata.

    - Ruolo Matematico dei 5 Pezzi Attivi (`OrbitalStationManager` — Scope 6-8h P1..P6):
      1. `orbital_ring` (40 stadi definitivi = 5 Tier x 8 segmenti): Stadio 1 in Energia (`2500`, prerequisito per
         lasciare P1), Stadi 2..40 in Iridio Puro con costi strettamente crescenti (`474.870` Iri cumulativi).
         Moltiplicatori per segmento Tier `(1.15, 1.52, 1.65, 1.74, 1.83)` e chiusura Tier `(x3, x4.5, x5.5, x7, x14)`.
         Scala Produzione & Logistica insieme lungo tutta la campagna fino al completamento su `Vespera-X2C` (P6)
         contribuendo per il `30%` (`~11.57 log10`) della forza di progressione:
         Mk I (`~9.18x` @ 8, P1-P2) -> Mk II (`~1.17e3x` @ 16, P3) -> Mk III (`~3.53e5x` @ 24, P4) ->
         Mk IV (`~2.09e8x` @ 32, P5) -> Mk V (`~3.68e11x` @ 40, P6) (`Test08`).
      2. `probe_dock` (3 livelli): sblocca `1 / 2 / 3` slot sonda e riduce i tempi di volo del `5% / 10% / 15%`.
      3. `mod_vault` (5 livelli): a Lv.1 sblocca asteroidi e convogli bonus; aumenta del `+25%/livello`
         (`1.0x -> 2.25x`) TUTTE le entrate in Iridio (asteroidi, esplorazioni sonde, spedizioni colonie).
      4. `mod_condenser` (5 livelli): sblocca/potenzia `+25%/livello` (`1.0x -> 2.25x`) la capacita' offline
         e aggiunge `+0.0005/s` per livello (`+0.0025/s` max) alla dissipazione termica `qOut` (Lv.1 gratuito
         al primo tap in FTUE su Endiora).
      5. `mod_astrolabe` (5 livelli): sblocca `1..5` slot Teorie Fisiche attive.

    - Nota di Scope (Post-Endgame Rimandato):
      * L'intero bilanciamento della Stazione (40 stadi dell'Anello Orbitale + 4 moduli/dock), delle 52 Ricerche,
        dei 15 Settori e delle 57 Teorie e' calibrato sulle prime ~6-8 ore attive fino al completamento di P6
        (`Vespera-X2C`). Il bilanciamento del post-endgame (loop infinito dopo P6, eventuali espansioni Mk VI+,
        prestigio multi-run avanzato) verra' progettato e bilanciato in una fase successiva dedicata.

    - Regola sulle Valute Stazione (`Test08`):
      * Livello/Stadio 1 di ogni struttura deve costare Energia (accessibile su P1-P2 per insegnare la meccanica),
        mentre tutti i livelli/stadi successivi (`>= 2`) devono costare Iridio Puro.


    ====================================================================================================
    13. STOCCAGGIO, PROGRESSIONE OFFLINE, NOTIFICHE PREMIO, OBIETTIVI & FLOTTA LEGACY
    ====================================================================================================
    - Stoccaggio & Progressione Offline (`GameManager.HandleOfflineProgress`):
      * Parametri attuali di riferimento (`Core_Systems.prefab` & `CampaignBalanceVerificationTests.Test01`):
        - `baseMaxOfflineSeconds = 7200` (2 ore base)
        - `offlineProductionRatio = 0.50` (50% della produzione stabile online)
      * Capacita' Massima Offline:
        `MaxOfflineSeconds = (baseMaxOfflineSeconds + StorageResearchBonus*1800) * (1 + theoryStorage) * condenserOfflineMult`
        Poiche' le ricerche `StorageCapacity` sono state rimosse, l'espansione offline e' guidata da
        `mod_condenser` (`+125%` a Lv.5 -> `4.5h`), mentre la resa e' amplificata da `Theory_Offline_Production`
        (`+75%` fino a `+400%`, che porta l'efficienza effettiva da `50%` fino a `250%`).
      * Nota di Coerenza: se in futuro si decide di aumentare `baseMaxOfflineSeconds` (es. verso 8h) o
        `offlineProductionRatio` (es. verso 1.0), occorre aggiornare contestualmente `Core_Systems.prefab`,
        `MasterBalanceApplierTool` e gli assert dedicati in `CampaignBalanceVerificationTests.Test01`.
      * Offline Iridio: `ProcessOfflineColonies(actualSeconds * MainLoopTempoScale)` deve sempre accreditare
        le spedizioni coloniali maturate entro `MaxOfflineSeconds`.
      * Cutoff di Sicurezza: `actualSeconds = Min(secondsAway, MaxOfflineSeconds)` (hard cap al 100% della finestra).

    - Notifiche Premio & Obiettivi Storia (`RewardNotificationManager`, `TutorialManager`):
      * Notifiche Energia (`60s` intervallo, `15s` di `EffectiveIncomePerSec`, max `2`): devono restare un
        piccolo bonus attivo senza sostituire la produzione passiva.
      * Convogli Bonus Iridio (`240..420s`, `0.75..1.25x` carico colonia, max `1`): incentivano la presenza
        attiva dopo la prima colonizzazione.
      * 20 Obiettivi Storia (`Story_Objectives`): verificare che `DynamicEnergy`, `PureIridium` e
        `SampleTheoryData` non eroghino premi sproporzionati rispetto al Tier in cui l'obiettivo viene completato.

    - Flotta Navi (`SpaceshipManager`):
      * Con il passaggio al Wormhole istantaneo, `SpaceshipManager.GetTotalSpaceshipSpeed()` ritorna `0`.
      * Finche' la flotta non viene rifunzionalizzata (o nascosta/rimossa dal flusso di spesa), tenere presente
        che `Spaceship_3` consumerebbe `~23.858` Iridio senza ritorno economico diretto: non includere la flotta
        nei calcoli dei Sinks richiesti dalla campagna finche' non avra' un effetto meccanico attivo.


    ====================================================================================================
    14. WORKFLOW OPERATIVO, FONTI DI VERITA' E CHECKLIST DI VERIFICA
    ====================================================================================================
    - Regola della Fonte Unica (`MasterBalanceApplierTool`):
      * Non modificare manualmente singoli `.asset` in `ResearchData/`, `Physical_Theory/` o `Sectors/Universal/`
        senza aggiornare `MasterBalanceApplierTool.cs`: ogni modifica deve passare dai preset centralizzati
        ed essere applicata con `Tools/Space Inc/Apply Master Balance Preset` (che sincronizza anche
        `Core_Systems.prefab` rispettando la protezione dei layout UI).

    - Checklist Obbligatoria dopo Ogni Intervento di Bilanciamento:
      1. [Monotonia Costi] Eseguire `GameSimulationTool.CheckTierMonotonicity`: 0 violazioni su tutti i 14 Tier.
      2. [Simulazione Pacing & Ripartizione 40/30/30] Verificare `GameSimulationTool.RunCampaignSimulation`:
         - `AveragePlayer` @ `6.0h`: P1..P6 completati in ~5.5h-8.2h, maxTier = 14, >= 3 pianeti con saturazione >= 50%.
         - Ripartizione pilastri su P6 (`1e40`): Ricerche `40% +/-2%`, Stazione `30% +/-2%`, Teorie `30% +/-2%`.
         - `OptimisticStation` @ `6.0h`: piu' veloce di `AveragePlayer`.
         - `PureZeroBonus` @ `6.0h`: NON completa P6.
         - Proporzionalita' `3.0h` / `6.0h` / `12.0h`: durata scala a ~0.5x / 1.0x / 2.0x; `PlanetValue` e
           `Raw/Logistics` invarianti.
      3. [Suite di Test] Eseguire `CampaignBalanceVerificationTests` (`Test01..Test13`), `UniversalSectorsTestSuite`, `TutorialObjectiveTestSuite` e `StabilityTestSuite`.
      4. [Integrita' Save & Reset] Se si aggiungono o modificano parametri persistenti, verificare `SaveData.cs`,
         `SaveManager.MigrateIfNeeded`, `PerformPlanetChangeReset`, `ExecuteResetAndLoad` (Quantum Reset) e
         `PerformFullHardReset`.

    ====================================================================================================
    */
}
