# STUDIO MATEMATICO E DI GAME DESIGN: ANALISI ARCHITETTURALE, CRITICITÀ DEI MODELLI E ROADMAP DI BILANCIAMENTO

**Progetto:** Space Inc. (`c:\Users\giova\Space_game`)  
**Data:** 18 Novembre 2026  
**Autore:** Teamwork Game Design & Mathematics Specialist  
**Documento:** Deliverable Ufficiale R1 / R2 — Game Design & Mathematics Study  
**Stato:** Definitivo ed Esaustivo  

---

## INDICE GENERALE

1. **Executive Summary & Panoramica Architetturale**
   - 1.1 Visione di Progetto e Filosofia di Design
   - 1.2 Architettura Software e Stack Tecnologico
   - 1.3 Mappa delle Dipendenze Matematiche e Sistemi Core
   - 1.4 Sintesi delle Fratture Matematiche e di Design
2. **Area 1: Economia e Produzione di Energia, Logistica, Termodinamica e Stoccaggio**
   - 2.1 Formule di Generazione e Produzione Passiva Lorda
   - 2.2 La Divergenza Radicale: Rimozione del Collo di Bottiglia $\min(\text{Gen}, \text{LogisticsCap})$
   - 2.3 Modello Termodinamico e Dimostrazione del "Thermal Lock" Permanente
   - 2.4 Dinamica dell'Energy Button e Mancanza di Guadagno su Singolo Tap
   - 2.5 Asimmetria delle Ricerche di Logistica: `LogisticsLevel` Inerte e Assenza di Ricerche Additive
   - 2.6 Meccanica di Stoccaggio ed Offline: Discrepanze con il Manifesto
3. **Area 2: Raccolta di Iridio dagli Asteroidi e dalle Sonde**
   - 3.1 Spawn Rate e Formule di Resa degli Asteroidi Planetari
   - 3.2 Il Difetto dell'Asteroide Dorato Planetario (Bug di Generazione)
   - 3.3 Asteroidi di Transito e Crociera: La Miniera Ipertrofica
   - 3.4 Rendita Passiva delle Sonde nei Settori Planetari
   - 3.5 Dimostrazione Matematica della Disparità: 1 Click Attivo = 6 Ore di Rendita Passiva
   - 3.6 Il Paradosso Economico: Sinks Cosmici da 50.000 Iridio vs Faucets Passivi
4. **Area 3: Tempi di Percorrenza delle Sonde**
   - 4.1 Formule di Calcolo del Tempo di Volo e Disaccoppiamento dalla Distanza
   - 4.2 Mappatura dei Tempi di Viaggio attraverso i 6 Pianeti e i 4 Tier
   - 4.3 Calcolo dei Tempi Morti: Fino a 4.5 Ore per un Singolo Settore Tier 4
   - 4.4 Il Collo di Bottiglia della Baia Logistica: Cap Artificiale al 20%
   - 4.5 Wormhole: Codice Morto per Assenza di Corpi Celesti Speciali (`RemoteStar`)
   - 4.6 Aberrazione Dati del Settore Introduttivo (`Sector_P1_T1_01`)
5. **Area 4: Guadagni delle Sonde in Iridio e Dati per le Teorie Fisiche**
   - 5.1 Formule di Rendimento in Iridio e Assenza di Scaling per Tier
   - 5.2 Generazione dei Pacchetti Dati (Data Points) per le Teorie Fisiche
   - 5.3 Il Difetto Critico dell'Azzeramento dell'Iridio Passivo Offline
   - 5.4 Fallimento Sistemico della Colonizzazione e degli Avamposti Autonomi
     - 5.4.1 Costi Elevati e Rendimento Nullo
     - 5.4.2 Blocco Matematico dell'Accumulo Energetico Locale
     - 5.4.3 Disconnessione Topologica: Settori Irraggiungibili dal Raggio di 0.5 AL
   - 5.5 Il Difetto No-Op del Modulo Vault (`mod_vault`)
6. **Area 5: Potenziamenti delle Teorie Fisiche (Perk Catalog & Exploit)**
   - 6.1 Catalogo Completo dei 12 BonusType e Asset Realizzati
   - 6.2 Teorie Fantasma e Asset Non Assegnati (`Theory_Cooling_01`)
   - 6.3 L'Exploit del Clamp al 99% dei Perk di Sconto e Annientamento dei Tier 3 e 4
   - 6.4 Il Loop Sinergico Dominante: Asteroid Farming che Uccide il Gameplay delle Sonde
   - 6.5 Il Difetto Critico di Reset della Flotta al Prestigio (`Spaceship_3` Wipe)
7. **Area 6: Progressione dei Costi e Curve di Ricerca/Potenziamento**
   - 7.1 Modello di Costo Esponenziale delle 55 Ricerche
   - 7.2 L'Anomalia delle Curve a "Fisarmonica": Il Crollo dei Tier Milestone 5 e 10
   - 7.3 Saturazione Prematura dell'Emitter Cap Planetario e Ricerche Spreco
   - 7.4 La Muraglia Invalicabile del Pianeta 6: Il Salto di 28 Ordini di Grandezza
   - 7.5 L'Inversione Illogica delle Distanze di Viaggio Interplanetario
8. **Impatto Complessivo sulla Game Experience**
   - 8.1 Crisi d'Identità: Da Esperienza Zen/Idle a Clicker Frenetico
   - 8.2 Frustrazione da Tempi Morti e Progression Roadblocks
   - 8.3 Disillusione del Giocatore di Fronte a Scelte Fittizie e Trappole Matematiche
   - 8.4 Tabella Sinottica delle Anomalie e Gravità
9. **Piano Operativo di Raccomandazioni e Priorità di Game Design**
   - 9.1 Matrice delle Priorità di Intervento (High / Medium / Low)
   - 9.2 Interventi di Massima Priorità (High Priority / Immediate Fixes)
   - 9.3 Interventi di Media Priorità (Medium Priority / Structural Balancing)
   - 9.4 Interventi di Bassa Priorità (Low Priority / Polish & QoL)
   - 9.5 Schema Preparatorio al Macro-Bilanciamento Numerico

---

# 1. EXECUTIVE SUMMARY & PANORAMICA ARCHITETTURALE

### 1.1 Visione di Progetto e Filosofia di Design
Il progetto **"Space Inc."** si propone come un videogioco per dispositivi mobili (Android e iOS) appartenente al genere **Idle/Incremental**, con una forte identità estetica e sonora ispirata a opere di fantascienza maestosa e contemplativa (*Interstellar*). A differenza dei tradizionali giochi clicker frenetici o caotici, l'intento originale formulato nelle specifiche di design (`project_context.md.txt`) definisce un'esperienza:
- **"Zen" ed elegante**: animazioni rilassanti, flussi particellari di energia al posto di sciami caotici di veicoli fisici, visuale orbitale remota dai toni profondi dello spazio profondo, colonne sonore stratificate su scale pentatoniche.
- **Strategica e bilanciata attorno a colli di bottiglia chiari**: il core loop originale poggia su tre variabili canoniche (ispirate al modello classico di *Egg Inc.*):
  1. *Generazione (Habitat/Emettitori)*: capacità di creare energia grezza.
  2. *Logistica (Shipping)*: capacità di trasportare e incassare energia; secondo le intenzioni di design, la logistica funge da collo di bottiglia rigido attraverso la formula:
     $$\text{EffectiveIncome} = \min(\text{GenerationRate}, \text{LogisticsCap})$$
  3. *Stoccaggio (Silos/Batterie)*: capacità di accumulo durante le sessioni offline.
- **Espansione cosmica a tappe**: progressione da una superficie planetaria (Terra/Aurelia) verso la colonizzazione di lune, fasce di asteroidi, stazioni orbitali, megastrutture (Anelli planetari, Sfere di Dyson) e viaggi verso 6 scenari a distanze crescenti culminanti nella singolarità galattica.

### 1.2 Architettura Software e Stack Tecnologico
Il motore di gioco è sviluppato in **Unity (C#)** con supporto multipiattaforma. Dal punto di vista architetturale e dell'infrastruttura numerica:
- **Gestione dei Grandi Numeri (`BreakInfinity.cs`)**: Per prevenire overflow numerici oltre il limite IEEE-754 a 64 bit ($1.79 \times 10^{308}$), tutte le variabili monetarie, i costi di upgrade e i tassi di produzione utilizzano la struct `BigDouble`.
- **Organizzazione a Manager Singleton**:
  - `GameManager`: Cuore pulsante dell'economia, orchestratore del ciclo di vita energetico, termodinamica, salvataggio e reset quantistico (Prestige).
  - `LogisticsManager`: Esposizione e notifica dello stato logistico.
  - `AsteroidManager` / `TransitAsteroidSpawner`: Generatori procedurali di eventi e faucet attivi di risorse.
  - `DroneManager`: Gestione della flotta di sonde, lancio missioni, scansione settori, avamposti di colonizzazione e archivio runtime delle Teorie Fisiche.
  - `ResearchManager`: Sistema di acquisto e calcolo dei costi delle tecnologie su 14 Tier.
  - `OrbitalStationManager` / `StationBonuses`: Gestione della Stazione Spaziale modulare e dell'Anello Orbitale planetario.
  - `PlanetManager`: Macchina a stati dei viaggi interplanetari e parametri degli scenari celesti.

### 1.3 Mappa delle Dipendenze Matematiche e Sistemi Core
L'economia poggia su due valute principali:
1. **Energia ($\text{Joule}$ / $\text{Valuta Standard}$)**: Valuta a crescita esponenziale, utilizzata per acquistare emettitori, ricerche, moduli della stazione spaziale e viaggi interplanetari.
2. **Iridio Puro ($\text{Pure Iridium}$)**: Valuta "hard" e rara, utilizzata per sbloccare e livellare le Teorie Fisiche, espandere gli slot della flotta sonde (`mod_comm`), finanziare la colonizzazione degli avamposti, completare le sezioni critiche dell'Anello Orbitale e acquistare la nave ammiraglia `Spaceship_3`.

```
                  +--------------------------------------------------------+
                  |                 FLUSSO ENERGETICO (ENERGY)             |
                  +--------------------------------------------------------+
                                              |
      [Emettitori Superficiali]               |
                *                             v
      [Moltiplicatori Ricerca] ----> [RawPassiveProduction]
                *                             |
      [Bonus Nodi Scientifici]                +--------------+
                *                                            | (Rapporto di Sovraccarico)
      [Moltiplicatore Pianeta]                               v
                *                          +-----------------------------------+
      [Bonus Teorie Fisiche]               | Modello Termodinamico (T=0..1)    |
                                           | qIn(Overload) vs qOut(Dissip.)    |
                                           +-----------------------------------+
                                                             |
                                                             v
    [LogisticsCap (Sostanzialmente Fisso)] --------> [ThermalEfficiency (1.0x -> 0.05x)]
                                                             |
                                                             v
                                                  [EffectiveIncomePerSec]
                                                             |
                                                             v
                                                  [CurrentEnergy Pool]

                  +--------------------------------------------------------+
                  |               FLUSSO IRIDIO (PURE IRIDIUM)             |
                  +--------------------------------------------------------+
         (Gioco Attivo)                                       (Gioco Passivo / Idle)
                |                                                        |
      [Asteroidi Planetari]                                     [Sonde di Esplorazione]
      Spawn: ogni 10-30 sec                                     Durata: da 30s a 2100s
      Resa: 2-10 Iridio/hit                                     Resa volo: 1-100 Iridio
      + Teorie Asteroidi (fino a +500%)                         + Data Points (TB per Teorie)
                |                                                        |
                v                                                        v
      ~1.000 - 39.000 Iridio/ora                                [Settori Completati]
                                                                Rendita: 1 - 25 Iridio/ora
                                                                (Zero rendita offline!)
                                                                         |
                +------------------------+-------------------------------+
                                         |
                                         v
                                [PureIridium Pool]
                                         |
     +-------------------+---------------+-------------------+--------------------+
     |                   |                                   |                    |
     v                   v                                   v                    v
[Teorie Fisiche]   [Moduli Stazione]                  [Anello Orbitale]      [Spaceship 3]
Cost: 10-900 Iri   Comm Tower: 1.610 Iri              Cost: 6.300 Iri        Cost: 23.858 Iri
Data: 3-72 TB      Vault: 9.075 Iri (Bug: No-Op)                             (Bug: Wipe Prestigio)
```

### 1.4 Sintesi delle Fratture Matematiche e di Design
L'ispezione analitica del codice sorgente e delle tabelle di dati rivela che il gioco si trova in uno stato di **profonda asimmetria e dissonanza matematica**. Le intenzioni progettuali descritte nel manifesto di design risultano interrotte da difetti architetturali, codice inerte, scorciatoie di implementazione e scalature disallineate di ordini di grandezza:
1. **La Logistica ha perso la sua funzione di Gate Economico**: Il vincolo $\min(\text{Produzione}, \text{Logistica})$ è stato rimosso. La logistica alimenta solo un modello termico difettoso che conduce inevitabilmente a un *Thermal Lock* permanente (efficienza 5%).
2. **Abisso tra Gioco Attivo e Idle (Rapporto 50:1)**: Un singolo click su un asteroide frutta 6 Iridio, pari a 6 ore di rendita passiva di un settore iniziale. Una sessione attiva di clicker genera decine di migliaia di Iridio all'ora, mentre il gameplay idle ne produce appena una cinquantina.
3. **Tradimento del Gameplay Offline**: Quando l'applicazione viene chiusa, la rendita passiva di Iridio dei settori si azzera del tutto a causa di un'omissione strutturale nel metodo `HandleOfflineProgress()`.
4. **Tempi Morti Paralizzanti nelle Sonde**: Le missioni sui settori avanzati richiedono fino a 35 minuti a volo per 8-9 voli consecutivi (oltre 4 ore di attesa su un singolo slot), aggravate dall'inutilizzabilità dei Wormhole (codice inerte) e dal cap della stazione limitato al 20%.
5. **Exploit del Clamp al 99% dei Sconti**: Perk percentuali configurati con valori $\ge 1.0$ (100%-300%) saturano all'istante il cap di sconto al 99% già a Livello 1, distruggendo l'utilità dei livelli successivi e rendendo l'intero Tier 4 privo di senso.
6. **Progressione a Fisarmonica e Barriere Impossibili**: I costi di ricerca nei tier intermedi crollano all'indietro di milioni di volte (Tier 5 più economico di Tier 4), per poi scontrarsi con il requisito del Pianeta 6 che salta di 28 ordini di grandezza ($10^{47}$).
7. **Trappole di Risorse e Wipe al Prestigio**: Il modulo `mod_vault` costa oltre 9.000 Iridio ma non esegue alcuna istruzione (`break;`), mentre `Spaceship_3` (23.858 Iridio) viene azzerata al prestigio.

Nei capitoli seguenti, ciascuna delle 6 aree viene vivisezionata con riferimenti al codice C#, formule rigorose e calcoli numerici espliciti.

---

# 2. AREA 1: ECONOMIA E PRODUZIONE DI ENERGIA, LOGISTICA, TERMODINAMICA E STOCCAGGIO

### 2.1 Formule di Generazione e Produzione Passiva Lorda
La generazione continua di energia in *Space Inc.* poggia sull'accumulo di "Emettitori" (unità produttive base presenti sulla superficie planetaria) combinato con una catena di moltiplicatori cumulativi.

*File di Riferimento:* `Assets/_Scripts/Managers/GameManager.cs`, righe 211–222:
```csharp
public BigDouble RawPassiveProduction
{
    get
    {
        BigDouble baseProd = EmitterCount * BaseEmissionPerUnit;
        BigDouble planetMultiplier = PlanetManager.Instance?.GetCurrentPlanetData()?.productionMultiplier ?? 1;
        double theoryIncomeBonus = DroneManager.Instance != null ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.GlobalIncome) : 0;
        double stationLabBonus = StationBonuses.Instance != null ? StationBonuses.Instance.GetEnergyProductionMultiplier() : 1.0;
        BigDouble finalMultiplier = ResearchMultiplier * EarningsBonus * planetMultiplier * (1.0 + theoryIncomeBonus) * stationLabBonus;
        return baseProd * finalMultiplier;
    }
}
```

La formula analitica della produzione passiva lorda ($P_{\text{raw}}$) è pertanto:
$$P_{\text{raw}} = \left( N_{\text{emit}} \times \beta_{\text{emit}} \right) \times \left( M_{\text{res}} \times M_{\text{nodes}} \times M_{\text{planet}} \times (1 + B_{\text{theory}}) \times M_{\text{lab}} \right)$$

Dove:
- $N_{\text{emit}}$: Numero attuale di emettitori attivi (`EmitterCount`).
- $\beta_{\text{emit}}$: Costante di emissione base per unità, cablata a `0.01` (`GameManager.cs:86`).
- $M_{\text{nodes}}$ (`EarningsBonus`): Moltiplicatore derivante dai nodi scientifici accumulati nei reset quantistici precedenti:
  $$M_{\text{nodes}} = 1.0 + (\text{ScientificNodes} \times 0.50)$$
- $M_{\text{planet}}$: Moltiplicatore statico dello scenario planetario attuale (`Planet_*.asset`):
  $$\text{P1 (Aurelia)}: 1.0 \quad|\quad \text{P2}: 5.0 \quad|\quad \text{P3}: 50.0 \quad|\quad \text{P4}: 500.0 \quad|\quad \text{P5}: 10.000 \quad|\quad \text{P6}: 500.000$$
- $M_{\text{res}}$ (`ResearchMultiplier`): Prodotto cumulativo di tutti i potenziamenti di ricerca di tipo produzione acquistati.
- $B_{\text{theory}}$: Somma dei bonus derivanti da teorie fisiche attive di tipo `GlobalIncome`.
- $M_{\text{lab}}$: Moltiplicatore del modulo `mod_lab` della Stazione Orbitale ($1.0 + 0.25 \times \text{Level}$).

La crescita automatica del numero di emettitori avviene ad un ritmo base:
$$\frac{dN_{\text{emit}}}{dt} = \text{BaseAutoGrowthSpeed} = 0.30 \text{ unità/sec} \quad (\text{GameManager.cs:104})$$
fino al raggiungimento dell'apice consentito (`EmitterCap`):
$$\text{EmitterCap} = \min(\text{ResearchEmitterCap}, \text{PlanetEmitterCap}) \quad (\text{GameManager.cs:633})$$

---

### 2.2 La Divergenza Radicale: Rimozione del Collo di Bottiglia $\min(\text{Gen}, \text{LogisticsCap})$

#### Il Mandato di Progetto Originale
Le specifiche di design in `project_context.md.txt` (righe 41, 99) e nel file di contesto architetturale `_ProjectContext.cs` (riga 76) sanciscono come pilastro fondante:
> *"Il guadagno effettivo è il MINIMO tra Produzione e Logistica (`Min(GenerationRate, LogisticsCap)`). Se la produzione supera la logistica, l'eccedenza viene persa."*

#### L'Implementazione Effettiva nel Codice
Ispezionando il getter della produzione effettiva in `Assets/_Scripts/Managers/GameManager.cs` (righe 224–232):
```csharp
public BigDouble EffectiveIncomePerSec
{
    get
    {
        // La produzione non è più tagliata rigidamente dalla logistica:
        // Tutta l'energia prodotta viene incassata, scalata solo dall'efficienza termica (0.0x .. 1.50x).
        return PotentialProductionWithButton * ThermalEfficiency;
    }
}
```

#### Dimostrazione della Rottura Economica
Nel codice reale, la funzione matematica $\min(\cdot)$ è stata **completamente eliminata**. La logistica non impone alcun tetto massimo alla quantità di energia incassabile al secondo.
- **Scenario Numerico**:
  - Supponiamo che un giocatore abbia potenziato gli emettitori fino a una produzione lorda $P_{\text{raw}} = 10.000.000 \text{ J/s}$.
  - Supponiamo che la capacità logistica sia rimasta al valore base $L_{\text{cap}} = 10 \text{ J/s}$.
  - Nel modello originale, l'incasso sarebbe stato rigorosamente limitato a:
    $$\text{Income} = \min(10.000.000, 10) = 10 \text{ J/s}$$
    costringendo il giocatore a investire risorse nella logistica prima di poter monetizzare la sua capacità produttiva.
  - Nel codice reale, anche nell'ipotesi di massimo surriscaldamento termico in cui l'efficienza scende al livello minimo consentito ($\text{ThermalEfficiency} = 0.05$), il reddito incassato è:
    $$\text{Income} = 10.000.000 \times 0.05 = 500.000 \text{ J/s}$$
- **Conclusione**: L'incasso effettivo supera la logistica nominale di **50.000 volte** ($500.000 \text{ vs } 10$). Il ruolo della logistica come cancello di progressione economico è stato interamente cancellato.

---

### 2.3 Modello Termodinamico e Dimostrazione del "Thermal Lock" Permanente

In sostituzione del collo di bottiglia rigido, il codice ha introdotto una simulazione di dissipazione termica continua.

*File di Riferimento:* `Assets/_Scripts/Managers/GameManager.cs`, righe 521–567:
```csharp
double overloadRatio = 0.0;
if (RawPassiveProduction > LogisticsCap && LogisticsCap > 0)
{
    overloadRatio = Math.Min(5.0, (RawPassiveProduction / LogisticsCap).ToDouble() - 1.0);
}
float qPassiveIn = (float)(overloadRatio * bottleneckHeatCoefficient);
float qIn = qPassiveIn + qButtonIn;
float qOut = (baseNaturalDissipation + CoolingResearchBonus) * (float)(1.0 + theoryCoolingBonus);
float netRate = qIn - qOut;
currentTemperature = Mathf.Clamp01(currentTemperature + (netRate * Time.deltaTime));
```

I parametri termici cablati nel motore (`GameManager.cs:120-138`) sono:
- Coefficiente di calore da sovraccarico passivo: $k_{\text{heat}} = 0.0040 \text{ s}^{-1}$ (`bottleneckHeatCoefficient`).
- Dissipazione naturale di base: $k_{\text{cool}} = 0.0020 \text{ s}^{-1}$ (`baseNaturalDissipation`).
- Rapporto massimo di sovraccarico calcolato: $\text{overloadRatio}_{\max} = 5.0$.
- Efficienza minima di throttling: $\eta_{\min} = 0.05$ (5%).
- Funzione di efficienza termica:
  $$\eta(T) = \operatorname{Lerp}(1.0, 0.05, T) = 1.0 - 0.95 \times T \quad \text{con } T \in [0.0, 1.0]$$

#### Dimostrazione Matematica del "Thermal Lock" (Meltdown Irreversibile)
1. **Condizione di Equilibrio Termico ($Q_{\text{in}} = Q_{\text{out}}$)**:
   In assenza di pressioni manuali del tasto ($q_{\text{ButtonIn}} = 0$) e senza ricerche di raffreddamento attive:
   $$Q_{\text{in}} = \text{overloadRatio} \times 0.0040$$
   $$Q_{\text{out}} = 0.0020$$
   Il riscaldamento netto è nullo ($Q_{\text{in}} - Q_{\text{out}} = 0$) quando:
   $$\text{overloadRatio} \times 0.0040 = 0.0020 \implies \text{overloadRatio} = \frac{0.0020}{0.0040} = 0.50$$
2. **Soglia Critica di Produzione**:
   Poiché $\text{overloadRatio} = \frac{P_{\text{raw}}}{L_{\text{cap}}} - 1.0$, abbiamo:
   $$\frac{P_{\text{raw}}}{L_{\text{cap}}} - 1.0 = 0.50 \implies \frac{P_{\text{raw}}}{L_{\text{cap}}} = 1.50$$
   Non appena la produzione lorda supera la logistica di appena il **50%** ($P_{\text{raw}} \ge 1.50 \times L_{\text{cap}}$), il calore in ingresso supera strutturalmente la dissipazione naturale ($Q_{\text{in}} > Q_{\text{out}}$).
3. **Runaway Verso il Meltdown Massivo**:
   Se la produzione lorda supera la logistica di un fattore $\ge 6.0$, l'indice di sovraccarico tocca il tetto massimo:
   $$\text{overloadRatio} = 5.0$$
   $$Q_{\text{in}} = 5.0 \times 0.0040 = 0.020 \text{ calore/s}$$
   Il tasso netto di riscaldamento diventa:
   $$\frac{dT}{dt} = Q_{\text{in}} - Q_{\text{out}} = 0.020 - 0.0020 = +0.018 \text{ s}^{-1}$$
   Il tempo necessario per passare dalla temperatura ideale ($T = 0.0$) al collasso termico totale ($T = 1.0$, efficienza al 5%) è di soli:
   $$\Delta t = \frac{1.0}{0.018} \approx \mathbf{55.5 \text{ secondi}}$$
4. **La Trappola di Blocco (Thermal Lock)**:
   Perché il sistema non si raffredda quando l'efficienza crolla al 5%?
   Perché nel codice, **$Q_{\text{in}}$ è calcolato su $P_{\text{raw}}$ (la produzione teorica pura), NON su $P_{\text{eff}}$ (l'energia effettivamente prodotta e incassata)**.
   Anche se la rete collassa al 5% di incasso, $P_{\text{raw}}$ rimane $10.000$, $Q_{\text{in}}$ rimane $0.020$, e la temperatura rimane permanentemente inchiodata a $1.00$.
   L'efficienza rimane al 5% a tempo indeterminato. Il giocatore si ritrova con l'incasso penalizzato del **95%**, rendendo 20 volte più lento accumulare l'energia necessaria a comprare gli upgrade logistici per uscirne.

---

### 2.4 Dinamica dell'Energy Button e Mancanza di Guadagno su Singolo Tap
L'Energy Button centrale è stato concepito con una curva di riscaldamento a tre fasi (`GameManager.cs:400-456, 1316-1388`):
1. **Fase 1: Safe Zone (0.0s – 7.0s di tenuta)**: Moltiplicatore cresce linearmente da $1.0\times$ a $3.0\times$ (`energyButton_MaxMultiplier`). Generazione termica: $q_{\text{ButtonIn}} = 0$.
2. **Fase 2: Overdrive (7.0s – 9.0s di tenuta)**: Bonus extra $+15\%$ (fino a $3.45\times$ di picco). Generazione termica: $q_{\text{ButtonIn}} = 0$.
3. **Fase 3: Thermal Hazard (oltre i 9.0s)**: Il moltiplicatore resta attivo ma inietta un calore cubico violentissimo:
   $$q_{\text{ButtonIn}} = 0.38 \times \left( \frac{t - 9.0}{4.0} \right)^3$$
   A $13.0$ secondi di pressione continua, il tasto genera $0.38 \text{ calore/s}$, pari a **190 volte** la dissipazione naturale della rete ($0.0020\text{/s}$), portando la temperatura a $1.0$ in meno di 3 secondi. Il sistema forza il distacco di sicurezza a $15.0$ secondi (`energyButton_MaxTotalHoldDuration`).

#### Il Difetto del Tap Singolo
Nelle specifiche di progetto (`project_context.md.txt:103`), l'utente doveva poter eseguire un tap manuale per generare energia immediata.
Nel codice attuale, `OnEnergyButtonPress()` si limita ad avviare la coroutine di accumulo temporale. Non è previsto alcun delta di energia istantaneo. Un giocatore mobile che tocca ripetutamente il tasto con tocchi rapidi (stile clicker tradizionale) produce **zero energia incrementale** e nessun beneficio di moltiplicatore, generando confusione cognitiva e una sensazione di input non responsivo.

---

### 2.5 Asimmetria delle Ricerche di Logistica: `LogisticsLevel` Inerte e Assenza di Ricerche Additive
La formula per la capacità logistica massima (`GameManager.cs:623`) è:
```csharp
baseLogistics = initialLogisticsCap + (LogisticsLevel * 5) + LogisticsResearchBonus;
LogisticsCap = baseLogistics * LogisticsMultiplier * planetMultiplier * (1.0 + theoryLogisticsBonus);
```
Dall'ispezione analitica del codice sorgente e delle risorse di gioco emergono tre gravi discrepanze:
1. **`LogisticsLevel` non viene mai incrementato**: In tutto il codebase (`Assets/_Scripts/`), non esiste una singola riga di codice che modifichi o incrementi `LogisticsLevel`. La variabile rimane perennemente inchiodata al valore di default $0$.
2. **Assenza Totale di Ricerche Additive per la Logistica**:
   Delle 55 ricerche serializzate in `Assets/Resources/ResearchData/`:
   - 0 ricerche sono di tipo additivo per la logistica.
   - Tutte le 13 ricerche logistiche esistenti sono di tipo moltiplicativo (`LogisticsMultiplier`).
   - Di conseguenza, `LogisticsResearchBonus` rimane permanentemente pari a $0$.
3. **Violazione del Collo di Bottiglia al "Minuto Zero"**:
   Poiché `initialLogisticsCap = 10` (`GameManager.cs:89`), all'inizio del gioco con 1 emettitore la produzione iniziale è:
   $$P_{\text{raw}} = 1 \times 0.01 = 0.01 \text{ J/s}$$
   La logistica di partenza è $10 \text{ J/s}$, ovvero **1.000 volte superiore alla produzione iniziale**. Nei primi 15-30 minuti di gioco la logistica non si fa mai sentire, contraddicendo la specifica di design del collo di bottiglia immediato. Nel Tier 1 di ricerca, inoltre, non è presente alcuna ricerca di logistica (esistono solo Produzione, Cap ed Efficienza Click). Non appena si sblocca il Tier 2 e la produzione scala a decine di J/s, il giocatore si scontra improvvisamente contro il muro dei 10 J/s senza aver mai incontrato una curva graduale di apprendimento.

---

### 2.6 Meccanica di Stoccaggio ed Offline: Discrepanze con il Manifesto
Il calcolo della produzione a gioco chiuso in `GameManager.cs:1226-1232` adotta le seguenti costanti:
- `baseMaxOfflineSeconds = 7200` (pari a sole **2 ore** di stoccaggio base).
- `offlineProductionRatio = 0.50` (la produzione offline è penalizzata al **50%** di quella online).
- Incremento da ricerca: `StorageResearchBonus.ToDouble() * 1800` (appena **30 minuti** aggiuntivi per livello).

#### Confronto con il Bilanciamento Previsto dal Manifesto
Nel file `_GameBalanceManifesto.cs` (righe 97–101), la specifica di posizionamento del gioco come titolo "Mobile Premium Zen" prescriveva:
- Tempo offline base: **8 ore** ($28.800$ secondi) per coprire l'intera notte di sonno del giocatore.
- Efficienza offline: **100%** ($1.0$), senza penalizzare il giocatore per aver chiuso l'applicazione.
- Incremento per livello di ricerca stoccaggio: $+2 \text{ ore}$ o $+4 \text{ ore}$ ($7.200\text{s}$ - $14.400\text{s}$).

L'implementazione attuale riduce drasticamente l'esperienza idle: un giocatore che lascia l'app chiusa per 8 ore riceve solo 1 ora di produzione equivalente effettiva ($2 \text{ ore} \times 0.50$), producendo frustrazione e disincentivando il rientro.

---

# 3. AREA 2: RACCOLTA DI IRIDIO DAGLI ASTEROIDI E DALLE SONDE

### 3.1 Spawn Rate e Formule di Resa degli Asteroidi Planetari
Mentre l'energia sostiene l'economia superficiale, il **Pure Iridium** governa le tecnologie avanzate. La fonte primaria a disposizione del giocatore sulla scena planetaria è il transito di asteroidi intercettabili tramite tocco a schermo.

*File di Riferimento:* `Assets/_Scripts/Managers/AsteroidManager.cs` e `Assets/_Scripts/AsteroidEvent.cs`:
- Intervallo di spawn base (`AsteroidManager.cs:8-9`):
  $$t_{\text{spawn}} \sim \operatorname{Uniform}(10.0, 30.0) \text{ secondi} \quad (\text{Media: } 20 \text{ secondi})$$
  Frequenza oraria media:
  $$f_{\text{asteroidi}} = \frac{3600}{20} = 180 \text{ asteroidi all'ora}$$
- Resa in Iridio per impatto riuscito (`AsteroidEvent.cs:127`):
  $$\text{Iri}_{\text{base}} \sim \operatorname{UniformInt}(2, 10) \quad (\text{Media: } 6.0 \text{ Iridio Puro})$$
- Modificatori da Teorie Fisiche:
  - Frequenza: $t_{\text{spawn}} = \frac{t_{\text{base}}}{1 + B_{\text{freq}}}$ con $B_{\text{freq}} \in [0.10, 5.00]$.
  - Rendimento: $\text{Iri}_{\text{reward}} = \operatorname{Round}(\text{Iri}_{\text{base}} \times (1 + B_{\text{reward}}))$.

---

### 3.2 Il Difetto dell'Asteroide Dorato Planetario (Bug di Generazione)
In `Assets/_Scripts/AsteroidEvent.cs` (righe 15, 133–135) è programmata una variante speciale ad alto rendimento:
```csharp
if (isGolden)
{
    iridiumReward *= 2;
}
```
Tuttavia, esaminando il metodo responsabile dell'istanziazione degli asteroidi in `Assets/_Scripts/Managers/AsteroidManager.cs` (righe 69–117):
```csharp
GameObject go = Instantiate(asteroidPrefab, spawnPos, Quaternion.identity);
AsteroidEvent ast = go.GetComponent<AsteroidEvent>();
if (ast != null)
{
    ast.Setup(trajectoryEnd, speed); // <--- NESSUNA ASSEGNAZIONE DI isGolden!
}
```
`AsteroidManager` non assegna né randomizza mai il flag `isGolden` al momento della generazione. Di conseguenza, **sulla scena planetaria ordinaria non compare mai alcun asteroide dorato**. L'effetto del raddoppio è interamente perduto per l'intera durata della campagna planetaria.

---

### 3.3 Asteroidi di Transito e Crociera: La Miniera Ipertrofica
Quando il giocatore avvia il viaggio di trasferimento tra due pianeti, la scena passa al controller `TransitAsteroidSpawner.cs` (righe 56–86):
- Intervallo di comparsa: $\operatorname{Uniform}(2.0, 4.5) \text{ secondi}$ (Media: $3.25 \text{ secondi}$).
- Tipi di asteroide:
  - $80\%$ Tier 2 Standard (media 6.5 Iridio).
  - $20\%$ Tier 1 Macro Asteroids: intercettandoli, si fratturano in 2–3 frammenti Tier 2 (media 2.5 frammenti).
- Probabilità Golden abilitata: $10\% - 12\%$ dei frammenti compare con `isGolden = true` ($2\times$ resa).
- Frequenza frammenti effettivi: $\approx 24 \text{ bersagli al minuto}$.

#### Rendimento Orario in Crociera Attiva:
$$\text{Resa} \approx 24 \text{ hits/min} \times 7.15 \text{ Iridio/hit} \approx 171.6 \text{ Iridio/minuto} = \mathbf{10.296 \text{ Iridio all'ora}}$$
La modalità di crociera produce oltre **10 volte** l'Iridio rispetto alla permanenza su un pianeta, trasformando il viaggio interplanetario in un'anomala farm di valuta rara.

---

### 3.4 Rendita Passiva delle Sonde nei Settori Planetari
La controparte passiva per la raccolta dell'Iridio è rappresentata dall'esplorazione e colonizzazione dei settori orbitali tramite sonde (`DroneManager.cs`). Ciascun pianeta possiede 11 settori mappati (`Assets/Resources/Sectors/Planet_1/`). Quando un settore raggiunge il 100% di scansione, attiva una rendita passiva oraria permanente:

| Settore Pianeta 1 | Tempo Volo | Scansioni Necessarie | Resa Drop per Volo | Rendita Passiva Oraria |
|---|---|---|---|---|
| `Sector_P1_T1_01` | 120 s | 1 scansione | 13 – 18 Iridio | **1 Iridio/ora** |
| `Sector_P1_T1_02` | 45 s | 3 scansioni | 1 – 3 Iridio | **1 Iridio/ora** |
| `Sector_P1_T1_03` | 60 s | 3 scansioni | 2 – 4 Iridio | **2 Iridio/ora** |
| `Sector_P1_T2_01` | 90 s | 4 scansioni | 3 – 6 Iridio | **2 Iridio/ora** |
| `Sector_P1_T2_02` | 130 s | 4 scansioni | 4 – 8 Iridio | **3 Iridio/ora** |
| `Sector_P1_T2_03` | 180 s | 4 scansioni | 5 – 10 Iridio | **4 Iridio/ora** |
| `Sector_P1_T3_01` | 300 s | 5 scansioni | 8 – 15 Iridio | **5 Iridio/ora** |
| `Sector_P1_T3_02` | 420 s | 5 scansioni | 10 – 20 Iridio | **7 Iridio/ora** |
| `Sector_P1_T3_03` | 600 s | 5 scansioni | 15 – 30 Iridio | **10 Iridio/ora** |
| `Sector_P1_T4_01` | 900 s | 6 scansioni | 25 – 50 Iridio | **15 Iridio/ora** |
| `Sector_P1_T4_02` | 1800 s | 6 scansioni | 50 – 100 Iridio | **25 Iridio/ora** |
| **TOTALE PIANETA 1** | — | **46 voli totali** | — | **75 Iridio/ora** |

---

### 3.5 Dimostrazione Matematica della Disparità: 1 Click Attivo = 6 Ore di Rendita Passiva

Mettiamo a confronto il valore matematico di una singola azione attiva del giocatore rispetto al rendimento del sistema passivo:
1. **Un singolo tocco su un asteroide planetario** eroga mediamente:
   $$\text{Reward}_{\text{tap}} = 6 \text{ Iridio Puro}$$
2. **Il settore `Sector_P1_T1_01` o `T1_02` completato al 100%** eroga:
   $$\text{Rendita}_{\text{settore}} = 1 \text{ Iridio all'ora}$$
3. **Rapporto di Conversione Temporale**:
   $$\text{Equivalenza} = \frac{6 \text{ Iridio}}{1 \text{ Iridio/ora}} = \mathbf{6.0 \text{ ORE di attesa passiva}}$$
   - **1 singolo click manuale** genera l'equivalente di **6 ore** di rendita passiva continua del settore.
   - **2 click manuali** (circa 40 secondi di attesa attiva) pareggiano l'intera produzione di una giornata di 12 ore.
   - **12 click manuali** su asteroidi (circa 4 minuti di gioco attivo) producono $72$ Iridio, pareggiando la rendita passiva dell'**intero Pianeta 1 al completo (tutti gli 11 settori al 100%)** per un'ora intera ($75 \text{ Iridio/ora}$).

Questo divario disintegra la motivazione psicologica a sviluppare la rete di sonde per scopi economici: la progressione passiva risulta insignificante rispetto alla raccolta manuale.

---

### 3.6 Il Paradosso Economico: Sinks Cosmici da 50.000 Iridio vs Faucets Passivi
Mappando l'intero fabbisogno di Pure Iridium per completare le strutture e le tecnologie del gioco:
- **Teorie Fisiche Permanenti** (12 linee, 3 livelli ciascuna): **$10.140$ Iridio**.
- **Moduli della Stazione Orbitale**:
  - `mod_comm` (Torre Telecomunicazioni, 5 livelli): $25 + 63 + 156 + 390 + 976 = \mathbf{1.610 \text{ Iridio}}$.
  - `mod_vault` (Deposito Vault Iridio, 5 livelli): $75 + 225 + 675 + 2.025 + 6.075 = \mathbf{9.075 \text{ Iridio}}$.
- **Megastruttura Anello Orbitale** (Stadi 3, 5, 7, 8): $50 + 250 + 1.000 + 5.000 = \mathbf{6.300 \text{ Iridio}}$.
- **Nave Ammiraglia `Spaceship_3`** (Livelli 1–8):
  $$\sum_{k=0}^{7} 1000 \times 1.30^k = 1000 \times \frac{1.30^8 - 1}{0.30} \approx \mathbf{23.858 \text{ Iridio}}$$
- **Fabbisogno Totale Sinks:** $\mathbf{> 50.983 \text{ Pure Iridium}}$.

#### Calcolo dei Tempi di Attesa per il Giocatore Idle
Un giocatore che desideri progredire seguendo il ritmo contemplativo "Zen/Idle", completando il Pianeta 1 ed affidandosi alla rendita passiva dei settori ($75 \text{ Iridio/ora}$):
$$\text{Tempo Necessario} = \frac{50.983 \text{ Iridio}}{75 \text{ Iridio/ora}} \approx \mathbf{680 \text{ ORE}} \ (\mathbf{\approx 28.3 \text{ GIORNI di esecuzione continua}})$$
Se consideriamo che nei settori iniziali la rendita è di soli $4 \text{ Iridio/ora}$ (completando i soli 3 settori Tier 1), occorrono **402 ore (16.7 giorni)** solo per sbloccare la Torre Telecomunicazioni. Senza un forsennato farming manuale sugli asteroidi, il gioco entra in un vicolo cieco matematico di stallo assoluto.

---

# 4. AREA 3: TEMPI DI PERCORRENZA DELLE SONDE

### 4.1 Formule di Calcolo del Tempo di Volo e Disaccoppiamento dalla Distanza

*File di Riferimento:* `Assets/_Scripts/Managers/DroneManager.cs`, righe 499–518 e 609–626:
```csharp
float condDurMult = condition != null ? Mathf.Max(0.1f, condition.durationMultiplier) : 1.0f;
float stationDurMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetProbeDurationMultiplier() : 1.0f;
float wormholeMult = GetWormholeDurationMultiplier(target);
float flightDuration = Mathf.Max(1f, target.durationSeconds * condDurMult * stationDurMult * wormholeMult);

if (availableFlightEvents != null && availableFlightEvents.Count > 0 && UnityEngine.Random.value <= 0.30f)
{
    ProbeFlightEventSO chosenEvent = RollRandomFlightEvent();
    if (chosenEvent != null)
    {
        flightDuration = Mathf.Max(1f, flightDuration * chosenEvent.durationMultiplier);
    }
}
```

La formula di calcolo del tempo di volo effettivo ($T_{\text{volo}}$) è:
$$T_{\text{volo}} = \max\left(1.0, \text{durationSeconds} \times M_{\text{cond}} \times M_{\text{station}} \times M_{\text{wormhole}} \times M_{\text{event}}\right)$$

#### Il Disaccoppiamento Radicale dalla Distanza Astrofisica
Nelle specifiche e nella definizione dell'asset `SectorTargetSO.cs` (righe 27, 42) compaiono due campi:
- `public float distanceLightYears;`
- `public int durationSeconds = 60;`

**Osservazione Critica:** La variabile `distanceLightYears` **non compare nella formula cinematica**. Il tempo di volo non dipende dalla velocità della sonda o dalla distanza fisica nello spazio, ma unicamente dal numero intero statico inserito a mano nel campo `durationSeconds`. Qualsiasi tecnologia di propulsione o ricalcolo di rotta non ha alcuna presa sulle coordinate astrofisiche del settore.

---

### 4.2 Mappatura dei Tempi di Viaggio attraverso i 6 Pianeti e i 4 Tier
Dall'estrazione analitica dei 66 file ScriptableObject in `Assets/Resources/Sectors/`:

| Pianeta | Tier 1 (Orbitale) | Tier 2 (Sistema Interno) | Tier 3 (Spazio Profondo) | Tier 4 (Fascia Interstellare) |
|---|---|---|---|---|
| **Pianeta 1 (Aurelia)** | 45s – 120s | 90s – 180s (1.5 – 3 min) | 300s – 600s (5 – 10 min) | 900s – 1800s (15 – 30 min) |
| **Pianeta 2** | 35s – 70s | 100s – 190s | 320s – 620s | 950s – 1850s (15.8 – 30.8 min) |
| **Pianeta 3** | 35s – 70s | 100s – 190s | 330s – 630s | 980s – 1900s (16.3 – 31.7 min) |
| **Pianeta 4** | 40s – 75s | 110s – 200s | 340s – 650s | 1000s – 1950s (16.6 – 32.5 min) |
| **Pianeta 5** | 40s – 75s | 110s – 200s | 350s – 660s | 1020s – 2000s (17.0 – 33.3 min) |
| **Pianeta 6** | 45s – 80s | 120s – 210s | 360s – 680s | 1050s – 2100s (17.5 – 35.0 min) |

---

### 4.3 Calcolo dei Tempi Morti: Fino a 4.5 Ore per un Singolo Settore Tier 4
Per completare un settore e renderlo pienamente operativo occorrono due fasi distinte:
1. **Fase di Scansione**: richiede da 1 a 6 missioni di ricognizione riuscite (`scansRequired`).
2. **Fase di Colonizzazione**: richiede obbligatoriamente 3 missioni con sonde di colonizzazione dedicate (`requiredColonizationProbes = 3`, `DroneManager.cs:574`).

#### Scenario Calcolato: Settore Interstellare Tier 4 (`Sector_P1_T4_02` o `Sector_P6_T4_02`)
- Durata base del singolo volo: $1.800 \text{ secondi} = 30 \text{ minuti}$ (fino a $2.100 \text{ s} = 35 \text{ min}$ su P6).
- Scansioni richieste per completamento scientifico: $6 \text{ voli}$.
- Sonde richieste per completamento colonizzazione: $3 \text{ voli}$.
- Numero totale di spedizioni necessarie su quel settore:
  $$N_{\text{voli}} = 6 + 3 = 9 \text{ spedizioni}$$
- Tempo cumulativo su singolo slot:
  $$T_{\text{totale}} = 9 \times 30 \text{ minuti} = \mathbf{270 \text{ minuti}} = \mathbf{4.5 \text{ ORE}}$$
Nel Pianeta 6, a 35 minuti a volo:
$$T_{\text{totale}} = 9 \times 35 \text{ minuti} = \mathbf{315 \text{ minuti}} = \mathbf{5.25 \text{ ORE}}$$

Avendo a disposizione inizialmente un solo slot di lancio (`unlockedSlots = 1`), il giocatore deve attendere oltre 4 ore e mezza di orologio durante le quali il sistema delle sonde è completamente monopolizzato da un singolo settore, senza alcuna interazione possibile se non attendere passivamente il ritorno della navetta.

---

### 4.4 Il Collo di Bottiglia della Baia Logistica: Cap Artificiale al 20%
Per mitigare i tempi di volo, il game design prevede il modulo `mod_logistics` ("Baia Logistica & Docks Sonde") nella Stazione Spaziale.

*File di Riferimento:* `Assets/_Scripts/StationBonuses.cs`, righe 77–82:
```csharp
public float GetProbeDurationMultiplier()
{
    int effectiveLevel = Mathf.Max(1, logisticsBayLevel);
    float reduction = (effectiveLevel - 1) * durationReductionPerLevel;
    return Mathf.Max(minDurationMultiplier, 1.0f - reduction);
}
```
Nei parametri serializzati dell'Inspector:
- `durationReductionPerLevel = 0.05f` ($-5\%$ per livello).
- `minDurationMultiplier = 0.20f` (riduzione massima consentita fino a $-80\%$, moltiplicatore $0.20\times$).

#### La Falla di Configurazione
In `Assets/_Scripts/Managers/OrbitalStationManager.cs` (riga 257), la definizione del pezzo della stazione impone:
```csharp
CreateOrGetModuleItem(sceneConfigs, "mod_logistics", StationModuleType.LogisticsBay, 
                      "Baia Logistica & Docks Sonde", StationPieceCurrency.Energy, 5e10, 4.0f, 5, "spaceship");
```
Il livello massimo del modulo è configurato rigidamente a **`maxLevel = 5`**.
Calcoliamo la riduzione effettiva raggiungibile al massimo livello:
$$\text{reduction}_{\max} = (5 - 1) \times 0.05 = 4 \times 0.05 = 0.20 \implies M_{\text{station}} = 1.0 - 0.20 = \mathbf{0.80}$$
Il moltiplicatore minimo ($0.20\times$) non può **mai** essere raggiunto. Lo sconto massimo accessibile al giocatore è solo del **$20\%$**, lasciando un volo di Tier 4 a un'estenuante durata di $1.440 \text{ secondi} = 24 \text{ minuti}$.

---

### 4.5 Wormhole: Codice Morto per Assenza di Corpi Celesti Speciali (`RemoteStar`)
Nel file `DroneManager.cs` (righe 1473–1481) è implementata una spettacolare meccanica di compressione temporale relativistica:
```csharp
public float GetWormholeDurationMultiplier(SectorTargetSO target)
{
    if (target != null && (target.tierDistanceLevel >= 4 || target.distanceLightYears >= 2.0f) && HasActiveWormhole())
    {
        return 0.25f; // -75% di durata viaggio!
    }
    return 1.0f;
}
```
Il metodo `HasActiveWormhole()` restituisce `true` solo se `isWormholeOpen == true`, impostato esclusivamente quando un settore con `target.celestialType == SectorCelestialType.RemoteStar` completa la costruzione della propria Sfera di Dyson (`DroneManager.cs:717-725`).

#### La Falla nel Database Asset
Ispezionando l'intero contenuto dei 66 file `.asset` nella cartella `Assets/Resources/Sectors/`:
- **Tutti i 66 settori hanno il campo `celestialType: 0` (`StandardBody`)**.
- **Nessun settore possiede il tipo `RemoteStar` (2) o `Singularity` (3)**.

Di conseguenza, `isWormholeOpen` non può mai diventare `true` nel corso di una partita regolare. Il modificatore $0.25\times$ (che avrebbe compresso i tempi da 30 minuti a 7.5 minuti) rappresenta **codice morto al 100%**, inaccessibile al giocatore.

---

### 4.6 Aberrazione Dati del Settore Introduttivo (`Sector_P1_T1_01`)
Nel generatore procedurale `SectorGeneratorTool.cs`, il settore primario di avvio (`P1_T1_01`) era stato progettato per durare $30 \text{ secondi}$ con una ricompensa di $1-2 \text{ Iridio}$, offrendo un feedback introduttivo immediato.
Nel file serializzato finale `Sector_P1_T1_01.asset`:
- `durationSeconds: 120` ($2 \text{ minuti}$).
- `minIridiumPerScan: 13, maxIridiumPerScan: 18`.
- Settore successivo `Sector_P1_T1_02`: `durationSeconds: 45`, `minIridium: 1, maxIridium: 3`.

Il primissimo settore che il giocatore approccia richiede **il triplo del tempo** del secondo ($120\text{s vs } 45\text{s}$) ed elargisce una ricompensa **10 volte più ricca**. Questa inversione rompe la curva di apprendimento naturale, facendo percepire il secondo settore come un'assurda regressione sia nei tempi che nei guadagni.

---

# 5. AREA 4: GUADAGNI DELLE SONDE IN IRIDIO E DATI PER LE TEORIE FISICHE

### 5.1 Formule di Rendimento in Iridio e Assenza di Scaling per Tier

*File di Riferimento:* `Assets/_Scripts/Managers/DroneManager.cs`, righe 863–875:
```csharp
int minIri = Mathf.Min(target.minIridiumPerScan, target.maxIridiumPerScan);
int maxIri = Mathf.Max(target.minIridiumPerScan, target.maxIridiumPerScan);
int baseIri = UnityEngine.Random.Range(minIri, maxIri + 1);
float totalMultiplier = drone.conditionIridiumMultiplier * eventMultiplier;
int iridiumGained = Mathf.RoundToInt(baseIri * totalMultiplier);
```

Analizziamo il rendimento temporale (Iridio all'ora per singolo slot attivo) confrontando i vari tier del Pianeta 1:
- **Settore T1_02** (Durata $45\text{s}$, resa media $2\text{ Iridio}$):
  $$\text{Resa Oraria} = \frac{3600}{45} \times 2 = \mathbf{160 \text{ Iridio/ora}}$$
- **Settore T2_01** (Durata $90\text{s}$, resa media $4.5\text{ Iridio}$):
  $$\text{Resa Oraria} = \frac{3600}{90} \times 4.5 = \mathbf{180 \text{ Iridio/ora}}$$
- **Settore T3_01** (Durata $300\text{s}$, resa media $11.5\text{ Iridio}$):
  $$\text{Resa Oraria} = \frac{3600}{300} \times 11.5 = \mathbf{138 \text{ Iridio/ora}}$$
- **Settore T4_02** (Durata $1800\text{s}$, resa media $75\text{ Iridio}$):
  $$\text{Resa Oraria} = \frac{3600}{1800} \times 75 = \mathbf{150 \text{ Iridio/ora}}$$

#### Il Paradosso della Curva Piatta
Il rendimento orario del sistema di sonde è una **linea orizzontale piatta** attorno a $150-180 \text{ Iridio/ora}$ su tutti i 4 tier.
Compiere una missione interstellare profonda di Tier 4 (che richiede centinaia di milioni di Joule per essere lanciata) frutta esattamente lo stesso Iridio per unità di tempo rispetto a inviare continuamente la sonda nel cortile orbitale di casa su un settore Tier 1. Non esiste alcun premio di rendimento sul rischio o sul costo dell'investimento.

---

### 5.2 Generazione dei Pacchetti Dati (Data Points) per le Teorie Fisiche
L'unica reale motivazione per cui il giocatore invia le sonde è la raccolta di pacchetti dati scientifici (misurati in **TB**), indispensabili per la ricerca teorica.

*File di Riferimento:* `Assets/_Scripts/Managers/DroneManager.cs`, righe 798–858:
- A ogni rientro di missione esplorativa, la sonda estrae un quantitativo discreto di pacchetti:
  $$N_{\text{drops}} \sim \operatorname{UniformInt}(\text{minDataDrops}, \text{maxDataDrops})$$
  - Tier 1–2: $1-2 \text{ pacchetti}$ ($+1 \text{ TB}$ ciascuno).
  - Tier 3–4: $1-3 \text{ pacchetti}$ ($+1 \text{ TB}$ ciascuno).
- Ciascun pacchetto viene assegnato alla teoria associata nel pool del settore (`SectorTheoryPoolItem`).
- Fabbisogno per avanzare di livello (`PhysicalTheorySO.cs:59-60`):
  $$\text{DataRequired}(L) = \text{baseDataRequired} \times (L + 1) \quad \text{con } L \in \{0, 1, 2\}$$
  - Base: $3 + 6 + 9 = 18 \text{ TB}$ totali.
  - Avanzata: $5 + 10 + 15 = 30 \text{ TB}$ totali.
  - Rivoluzionaria: $8 + 16 + 24 = 48 \text{ TB}$ totali.
  - Unificata: $12 + 24 + 36 = 72 \text{ TB}$ totali.

Una volta raggiunto il livello massimo ($L=3$), i dati eccedenti possono essere convertiti in Iridio (`ArtifactsMenuUI.cs:242`):
$$\text{Iridio} = \text{accumulatedData} \times \text{iriPerTB} \quad \text{con } \text{iriPerTB} \in \{1, 3, 5, 10\}$$

---

### 5.3 Il Difetto Critico dell'Azzeramento dell'Iridio Passivo Offline

Questo rappresenta uno dei **difetti più distruttivi per l'intera esperienza di gioco**.

#### Come Funziona a Gioco Attivo
In `Assets/_Scripts/Managers/GameManager.cs` (righe 376–391), nel metodo `Update()`:
```csharp
// --- RENDITA PASSIVA IRIDIO DA SETTORI MAPPATI ---
if (DroneManager.Instance != null && DroneManager.Instance.sectorDatabase != null)
{
    int totalPassivePerHour = DroneManager.Instance.GetTotalPassiveIridiumPerHour();
    if (totalPassivePerHour > 0)
    {
        double iridiumPerSec = (double)totalPassivePerHour / 3600.0;
        _passiveIridiumAccumulator += iridiumPerSec * Time.deltaTime;
        if (_passiveIridiumAccumulator >= 1.0)
        {
            int iridiumToAdd = (int)_passiveIridiumAccumulator;
            _passiveIridiumAccumulator -= iridiumToAdd;
            AddPureIridium(iridiumToAdd);
        }
    }
}
```

#### Cosa Succede Quando il Gioco Viene Chiuso
Quando il giocatore esce dal gioco o spegne lo schermo dello smartphone, all'avvio successivo interviene il metodo `HandleOfflineProgress(string lastSaveTimeStr)` (`GameManager.cs:1167-1287`):
- Viene calcolato il tempo trascorso (`secondsAway`).
- Viene calcolata l'Energia offline accumulata (`actualEarnings`).
- Vengono calcolati gli Emettitori generati passivamente (`rawGrowth`).
- Viene simulata la dissipazione termica della rete.

**L'OMISSIONE STRUTTURALE:**
Nel metodo `HandleOfflineProgress()` **NON ESISTE ALCUNA RIGA DI CODICE DEDICATA ALL'IRIDIO PASSIVO**.
L'accumulatore `_passiveIridiumAccumulator` vive esclusivamente nell'`Update()`. Durante il sonno offline del dispositivo:
$$\text{Iridio Passivo Guadagnato Offline} = \mathbf{0 \text{ Pure Iridium}}$$

Un giocatore che ha faticato per scansionare e colonizzare tutti gli 11 settori di un pianeta, aspettandosi di risvegliarsi il mattino seguente con centinaia di Iridio accumulati, trova il contatore di Iridio esattamente fermo alla cifra del giorno prima. La promessa di "Rendita Oraria Passiva" esposta nei pannelli dell'interfaccia utente è completamente fallata: la rendita viene erogata solo ed esclusivamente a schermo acceso con l'app in primo piano.

---

### 5.4 Fallimento Sistemico della Colonizzazione e degli Avamposti Autonomi

Il sistema di colonizzazione degli avamposti (`Autonomous Outpost Network`) rappresenta un'idea di design eccellente sulla carta: permettere ai settori completati di trasformarsi in stazioni di lancio autonome in grado di inviare sonde verso settori adiacenti. Tuttavia, la sua implementazione matematica soffre di tre rotture letali.

#### 5.4.1 Costi Elevati e Rendimento Nullo
- Per colonizzare un settore già scansionato al 100% servono 3 sonde di colonizzazione dedicate (`DroneManager.cs:574`).
- Ciascuna sonda consuma un costo ingente di Energia e una tassa fissa di Iridio Puro:
  $$\text{Costo Iridio Sonda} = 5 \times \text{tierDistanceLevel} \quad (5, 10, 15, 20 \text{ Iridio per lancio})$$
  Colonizzare un singolo settore richiede quindi da 15 a 60 Iridio Puro.
- Al rientro, la sonda di colonizzazione restituisce **0 Energia, 0 Iridio e 0 Data Points** (`ClaimDrone`, righe 761–763).
- **Rendimento del settore colonizzato**: La rendita oraria di Iridio era già stata sbloccata con la scansione scientifica. Colonizzare il settore **non aumenta la rendita passiva di Iridio**.

#### 5.4.2 Blocco Matematico dell'Accumulo Energetico Locale
Un avamposto colonizzato genera energia locale dedicata ai lanci autonomi (`DroneManager.cs:1227-1230`):
$$\text{localEnergyPerSec} = 50 \text{ J/s}$$
Per poter lanciare una sonda autonoma verso un settore adiacente, l'avamposto deve accumulare:
$$\text{Costo Necessario} = 2.0 \times \text{targetSector.costPerScan}$$

Calcoliamo il tempo necessario per un avamposto per accumulare l'energia sufficiente a lanciare una singola sonda:
- **Verso un settore T2 del Pianeta 1** ($50.000 \text{ J}$):
  $$t = \frac{50.000}{50} = 1.000 \text{ secondi} \approx \mathbf{16.6 \text{ minuti}}$$
- **Verso un settore T3 del Pianeta 1** ($16.000.000 \text{ J}$):
  $$t = \frac{16.000.000}{50} = 320.000 \text{ secondi} \approx \mathbf{88.8 \text{ ORE}} = \mathbf{3.7 \text{ GIORNI}}$$
- **Verso un settore T4 del Pianeta 1** ($240.000.000 \text{ J}$):
  $$t = \frac{240.000.000}{50} = 4.800.000 \text{ secondi} \approx \mathbf{55.5 \text{ GIORNI}}$$
- **Verso un settore T4 del Pianeta 6** ($1.2 \times 10^{14} \text{ J}$):
  $$t = \frac{1.2 \times 10^{14} \times 2}{50} = 4.8 \times 10^{12} \text{ secondi} \approx \mathbf{152.000 \text{ ANNI}}$$

Poiché `localEnergyPerSec` è un valore fisso di 50 J/s slegato dall'economia planetaria, l'avamposto autonomo è matematicamente congelato e inutilizzabile oltre il primissimo Tier.

#### 5.4.3 Disconnessione Topologica: Settori Irraggiungibili dal Raggio di 0.5 AL
In `DroneManager.cs` (righe 1450–1460):
```csharp
float range = outpostSector.GetAutonomousOutpostRange(); // Restituisce 0.5f Anni Luce fisso
float distDelta = Mathf.Abs(candidate.distanceLightYears - outpostSector.distanceLightYears);
if (distDelta <= range) adjacent.Add(candidate);
```
Verifichiamo le distanze astrofisiche serializzate negli asset del Pianeta 1:
- Distanza tra T3_01 ($0.72 \text{ AL}$) e T3_02 ($1.25 \text{ AL}$): $\Delta = 0.53 \text{ AL} > 0.50 \text{ AL}$ $\implies$ **FUORI PORTATA!**
- Distanza tra T3_02 ($1.25 \text{ AL}$) e T3_03 ($1.80 \text{ AL}$): $\Delta = 0.55 \text{ AL} > 0.50 \text{ AL}$ $\implies$ **FUORI PORTATA!**
- Distanza tra T3_03 ($1.80 \text{ AL}$) e T4_01 ($2.85 \text{ AL}$): $\Delta = 1.05 \text{ AL} > 0.50 \text{ AL}$ $\implies$ **FUORI PORTATA!**
- Distanza tra T4_01 ($2.85 \text{ AL}$) e T4_02 ($4.50 \text{ AL}$): $\Delta = 1.65 \text{ AL} > 0.50 \text{ AL}$ $\implies$ **FUORI PORTATA!**

**Conseguenza**: `GetAdjacentTargetsForOutpost()` restituisce una lista **vuota** per tutti i settori di Tier 3 avanzato e Tier 4. L'intera fascia spaziale esterna è geometricamente scollegata. La rete di colonizzazione autonoma muore all'inizio del gioco per isolamento topologico.

---

### 5.5 Il Difetto No-Op del Modulo Vault (`mod_vault`)
Nella Stazione Orbitale, il modulo `mod_vault` viene presentato con la descrizione altisonante:
> *"Deposito Vault Iridio Orbitale: Serbatoi di stoccaggio minerario pressurizzato in orbita. Massimizza l'efficienza di accumulo e conservazione dell'Iridio Puro."*

Il costo per potenziare questo modulo scala in maniera aggressiva (`OrbitalStationManager.cs:267-269`):
- Base: $75 \text{ Iridio}$, moltiplicatore $3.0\times$ su 5 livelli:
  $$\text{Costi per Livello} = [75, 225, 675, 2.025, 6.075] \implies \mathbf{Totale: 9.075 \text{ Pure Iridium}}$$

Esaminiamo l'handler di acquisto in `Assets/_Scripts/Managers/OrbitalStationManager.cs` (righe 568–570):
```csharp
switch (piece.id)
{
    case "mod_logistics": StationBonuses.Instance.UpgradeLogisticsBay(1); break;
    case "mod_comm": StationBonuses.Instance.UpgradeCommunicationModule(1); break;
    case "mod_lab": StationBonuses.Instance.UpgradeOrbitalLab(1); break;
    case "mod_solar": GameManager.Instance.CoolingResearchBonus += 0.15f; break;
    case "mod_vault":
        break; // <--- NO-OP COMPLETO!
}
```
L'istruzione eseguita è un letterale `break;`. Il giocatore investe oltre 9.000 unità della risorsa più preziosa del gioco e il codice **non applica alcun effetto**. Nessuna variabile economica, moltiplicatore di stoccaggio o accumulo di Iridio viene alterato.

---

# 6. AREA 5: POTENZIAMENTI DELLE TEORIE FISICHE (PERK CATALOG & EXPLOIT)

### 6.1 Catalogo Completo dei 12 BonusType e Asset Realizzati
In `Assets/_Scripts/Data/PhysicalTheorySO.cs` (righe 5–19) sono definiti 12 tipi di bonus nell'enum `TheoryBonusType`.
Ispezionando la directory `Assets/Resources/Physical_Theory/`, sono presenti esattamente **33 asset ScriptableObject**:

| Indice | `TheoryBonusType` | Asset Esistenti | Stato di Copertura |
|---|---|---|---|
| 0 | `StorageCapacity` | *Nessuno* | **FANTASMA** (0 asset creati) |
| 1 | `EmitterGrowthSpeed` | *Nessuno* | **FANTASMA** (0 asset creati) |
| 2 | `GlobalIncome` | `Theory_Income_01` .. `_04` | Completa (4 Rarità) |
| 3 | `LogisticsCap` | `Theory_Logistic_01` .. `_04` | Completa (4 Rarità) |
| 4 | `ScientificNodesGain` | *Nessuno* | **FANTASMA** (0 asset creati) |
| 5 | `OfflineProduction` | `Theory_Offline_Production_01` .. `_04` | Completa (4 Rarità) |
| 6 | `AsteroidFrequency` | `Theory_Asteroid_Frequency_01` .. `_04` | Completa (4 Rarità) |
| 7 | `AsteroidIridiumReward` | `Theory_Asteroid_Reward_01` .. `_04` | Completa (4 Rarità) |
| 8 | `ResearchCostDiscount` | `Theory_Research_cost_discount_01` .. `_04` | Completa (4 Rarità) |
| 9 | `SpacecraftAndTravelDiscount` | `Theory_Spacecraft_Discount_01` .. `_04` | Completa (4 Rarità) |
| 10 | `DroneCostDiscount` | `Theory_Drone_cost_discount_01` .. `_04` | Completa (4 Rarità) |
| 11 | `CoolingDissipationBonus` | Solo `Theory_Cooling_01` | **Incompleta** (1 solo asset, manca Rarità 1, 2, 3) |

---

### 6.2 Teorie Fantasma e Asset Non Assegnati (`Theory_Cooling_01`)
Dall'ispezione incrociata dei 66 settori:
1. **Tre BonusType Fantasma**: I bonus `StorageCapacity`, `EmitterGrowthSpeed` e `ScientificNodesGain` sono completamente assenti dal gioco, non esistendo alcun file asset corrispondente.
2. **`Theory_Cooling_01` è Inottenibile**: L'unico asset creato per la dissipazione termica (`Theory_Cooling_01.asset`) ha GUID non referenziato in nessuno dei 66 settori del database. In condizioni di gioco normale è **totalmente impossibile da sbloccare**.
3. **Settore Introduttivo Vuoto**: Il settore `Sector_P1_T1_01` ha `exclusiveTheoryReward: null` e pool vuoto, negando al giocatore una ricompensa teorica al primissimo traguardo.

---

### 6.3 L'Exploit del Clamp al 99% dei Perk di Sconto e Annientamento dei Tier 3 e 4

Esaminiamo la configurazione dei bonus percentuali per le teorie di sconto sui costi (Ricerche, Sonde, Veicoli):
- **Rarità 0 (Base)**: `baseBonusValue = 0.10` (+10%), `bonusPerLevel = 0.05` (+5%). A Liv 3: $+20\%$.
- **Rarità 1 (Avanzata)**: `baseBonusValue = 0.30` (+30%), `bonusPerLevel = 0.10` (+10%). A Liv 3: $+50\%$.
- **Rarità 2 (Rivoluzionaria)**: `baseBonusValue = 1.00` (+100%), `bonusPerLevel = 0.25` (+25%). A Liv 3: $+150\%$.
- **Rarità 3 (Unificata)**: `baseBonusValue = 3.00` (+300%), `bonusPerLevel = 1.00` (+100%). A Liv 3: $+500\%$.

Ispezioniamo il codice nei sistemi consumatori (`ResearchItem.cs:141`, `SpaceshipItem.cs:73`, `DroneManager.cs:488`):
```csharp
double discount = DroneManager.Instance.GetTheoryBonus(TheoryBonusType.ResearchCostDiscount);
discount = System.Math.Clamp(discount, 0.0, 0.99); // Hard cap al 99%
finalCost = baseCost * (1.0 - discount);
```

#### Dimostrazione Matematica dell'Annullamento dei Tier
1. **Tier 3 (Rivoluzionaria) al Livello 1**:
   $$\text{discount} = 1.00 \implies \operatorname{Clamp}(1.00, 0, 0.99) = \mathbf{0.99} \quad (\mathbf{99\% \text{ di sconto effettivo}})$$
2. **Tier 3 (Rivoluzionaria) al Livello 2**:
   $$\text{discount} = 1.00 + 0.25 = 1.25 \implies \operatorname{Clamp}(1.25, 0, 0.99) = \mathbf{0.99}$$
3. **Tier 3 (Rivoluzionaria) al Livello 3**:
   $$\text{discount} = 1.00 + 0.50 = 1.50 \implies \operatorname{Clamp}(1.50, 0, 0.99) = \mathbf{0.99}$$
4. **Tier 4 (Unificata) a Qualsiasi Livello (1, 2 o 3)**:
   $$\text{discount} = 3.00 \dots 5.00 \implies \operatorname{Clamp}(\dots, 0, 0.99) = \mathbf{0.99}$$

#### Conseguenze Catastrofiche di Design:
- **Upgrade Trappola**: Potenziare la teoria di Tier 3 da Livello 1 a Livello 3 consuma 40 TB e 200 Iridio Puro per conferire **esattamente il $0\%$ di vantaggio aggiuntivo**.
- **Tier 4 Completamente Morto**: L'intero Tier 4 (Unificata) di tutti e tre i perk di sconto è al $100\%$ ridondante e inutile, poiché il tetto del 99% viene già raggiunto dal Tier 3 Livello 1.
- **Rottura dell'Economia Energetica**: Con uno sconto fisso del 99% (costi divisi per 100), il giocatore aggira interi ordini di grandezza della curva di progressione energetica.

---

### 6.4 Il Loop Sinergico Dominante: Asteroid Farming che Uccide il Gameplay delle Sonde
Se il giocatore equipaggia negli slot attivi (`maxActiveTheories = 3`) le seguenti due teorie al massimo livello:
1. `Theory_Asteroid_Frequency_04` (Livello 3): bonus $+500\%$ alla frequenza ($B_{\text{freq}} = 5.0$).
2. `Theory_Asteroid_Reward_04` (Livello 3): bonus $+500\%$ alla ricompensa ($B_{\text{reward}} = 5.0$).

#### Calcolo del Rendimento Esasperato:
- Nuovo intervallo di comparsa degli asteroidi planetari:
  $$t_{\text{spawn}} = \frac{\operatorname{Uniform}(10.0, 30.0)}{1 + 5.0} = [1.67, 5.00] \text{ secondi} \quad (\text{Media: } 3.33 \text{ s})$$
- Ricompensa per singolo asteroide:
  $$\text{Iri} = \operatorname{UniformInt}(2, 10) \times (1 + 5.0) = [12, 60] \text{ Iridio} \quad (\text{Media: } 36 \text{ Iridio})$$
  Se compare un asteroide dorato in crociera (o corretto su pianeta): **24 – 120 Iridio**.
- In 1 minuto di gioco compaiono $\approx 18 \text{ asteroidi}$.
- **Flusso Orario di Pure Iridium**:
  $$\text{Resa Attiva} = 18 \text{ hits/min} \times 36 \text{ Iri} \approx 648 \text{ Iridio/min} = \mathbf{38.880 \text{ Pure Iridium all'ora}}$$

A questo ritmo, i 50.000 Iridio dell'intero endgame vengono farmati in appena **80 minuti di click continuo**. L'infrastruttura delle sonde (che eroga 75 Iridio/ora) diventa un orpello insignificante.

---

### 6.5 Il Difetto Critico di Reset della Flotta al Prestigio (`Spaceship_3` Wipe)
Nel gioco esistono tre navi spaziali. La terza (`Spaceship_3`) costa esclusivamente Pure Iridium, richiedendo **23.858 Iridio Puro** per raggiungere il Livello 8.
Ispezioniamo il metodo di Quantum Reset in `Assets/_Scripts/Managers/GameManager.cs` (riga 723):
```csharp
if (spaceshipManager != null)
{
    foreach(var ship in spaceshipManager.fleet)
        ship.currentLevel = 0; // <--- RESET INTEGRALE DELLA FLOTTA!
}
```
Durante il prestigio, l'energia e gli emettitori vengono resettati (comportamento corretto di genere Idle), ma il codice azzera anche la flotta di navi, **distruggendo per sempre 23.858 Pure Iridium investiti dal giocatore**, senza alcun rimborso. Poiché l'Iridio è la valuta permanente "hard" accumulata attraverso le epoche cosmiche, cancellare l'investimento della nave ammiraglia rappresenta un difetto grave che genera shock e rabbia nel giocatore.

---

# 7. AREA 6: PROGRESSIONE DEI COSTI E CURVE DI RICERCA/POTENZIAMENTO

### 7.1 Modello di Costo Esponenziale delle 55 Ricerche
Il catalogo delle 55 ricerche distribuite su 14 Tier adotta la classica formula di crescita esponenziale (`ResearchItem.cs:131`):
$$\text{Cost}(L) = \text{baseCost} \times (\text{costFactor})^L \quad \text{con } L \in [0, \text{maxLevel}-1]$$

Tabella sinottica dei parametri chiave per ciascun Tier:

| Tier | Ricerca Esempio | Costo Base | Cost Factor | Max Level | Costo Ultimo Livello (Energia) |
|---|---|---|---|---|---|
| **Tier 1** | `01_res_t1_prod` | $0.20$ | $1.35$ | 30 | $1.20 \times 10^3 \text{ (1.2k)}$ |
| **Tier 2** | `05_res_t2_prod` | $1.500$ | $1.45$ | 40 | $2.95 \times 10^9 \text{ (2.95B)}$ |
| **Tier 3** | `09_res_t3_prod` | $35.000$ | $1.55$ | 40 | $9.38 \times 10^{11} \text{ (938B)}$ |
| **Tier 4** | `12_res_t4_prod` | $2.0 \times 10^6$ | $1.60$ | 50 | $\mathbf{2.00 \times 10^{16} \text{ (20 Quadrilioni)}}$ |
| **Tier 5 (Milestone)** | `16_res_t5_prod` | $\mathbf{5.0 \times 10^9}$ | $3.50$ | 5 | $\mathbf{7.50 \times 10^{11} \text{ (750 Miliardi)}}$ |
| **Tier 6** | `20_res_t6_prod` | $1.0 \times 10^{13}$ | $1.65$ | 50 | $4.54 \times 10^{23}$ |
| **Tier 7** | `24_res_t7_prod` | $5.0 \times 10^{17}$ | $1.70$ | 50 | $9.80 \times 10^{28}$ |
| **Tier 8** | `28_res_t8_prod` | $1.0 \times 10^{23}$ | $1.75$ | 50 | $8.13 \times 10^{34}$ |
| **Tier 9** | `32_res_t9_prod` | $5.0 \times 10^{29}$ | $1.80$ | 50 | $\mathbf{1.62 \times 10^{42}}$ |
| **Tier 10 (Milestone)** | `36_res_t10_prod` | $\mathbf{1.0 \times 10^{37}}$ | $4.00$ | 5 | $\mathbf{2.56 \times 10^{39}}$ |
| **Tier 11** | `40_res_t11_prod` | $1.0 \times 10^{43}$ | $1.85$ | 50 | $1.23 \times 10^{56}$ |
| **Tier 12** | `44_res_t12_prod` | $5.0 \times 10^{51}$ | $1.90$ | 50 | $2.28 \times 10^{65}$ |
| **Tier 13** | `48_res_t13_prod` | $1.0 \times 10^{61}$ | $1.95$ | 50 | $1.63 \times 10^{75}$ |
| **Tier 14 (Milestone)** | `52_res_t14_prod` | $1.0 \times 10^{72}$ | $4.50$ | 5 | $4.10 \times 10^{74}$ |

---

### 7.2 L'Anomalia delle Curve a "Fisarmonica": Il Crollo dei Tier Milestone 5 e 10

In un gioco idle ben bilanciato, il costo delle tecnologie segue una funzione strettamente monotona crescente: il primo livello del Tier $N+1$ deve costare più o essere commensurabile agli ultimi livelli del Tier $N$.
In *Space Inc.* si verifica un'anomalia matematica a "fisarmonica" sbalorditiva:

#### Il Crollo nel Passaggio Tier 4 $\rightarrow$ Tier 5:
- L'ultimo livello della ricerca di produzione di Tier 4 (`12_res_t4_prod`, Livello 50) costa:
  $$\text{Costo}_{\text{T4\_max}} = 2.0 \times 10^6 \times 1.60^{49} \approx \mathbf{2.00 \times 10^{16} \text{ Energia}}$$
- Il primo livello della ricerca di produzione di Tier 5 (`16_res_t5_prod`, Livello 1) costa:
  $$\text{Costo}_{\text{T5\_base}} = \mathbf{5.00 \times 10^9 \text{ Energia}}$$
  Il Tier 5 è **4 milioni di volte più economico** del tetto del Tier 4!
- L'intero Tier 5 (tutti i 5 livelli) si completa con un costo cumulativo di appena:
  $$\text{Costo}_{\text{T5\_totale}} \approx \mathbf{7.50 \times 10^{11} \text{ Energia}}$$
  ovvero **26.000 volte inferiore** al costo sostenuto per completare il solo Tier 4!

Un giocatore che ha faticosamente accumulato $10^{16}$ di energia per completare il Tier 4 sblocca il Tier 5 e si ritrova a poter acquistare istantaneamente tutti i 5 livelli in una frazione di secondo senza alcun attrito.

#### La Replica nel Passaggio Tier 9 $\rightarrow$ Tier 10:
- Il costo massimo di Tier 9 tocca $\mathbf{1.62 \times 10^{42} \text{ Energia}}$.
- Il Tier 10 parte da $\mathbf{1.00 \times 10^{37} \text{ Energia}}$ ($160.000$ volte più economico) e si chiude al Livello 5 a $\mathbf{2.56 \times 10^{39} \text{ Energia}}$ ($630$ volte inferiore a Tier 9).
- Subito dopo, il Tier 11 decolla improvvisamente a $1.0 \times 10^{43}$ base e schizza a $10^{56}$.

Questi crolli distruggono la percezione di continuità della sfida economica, alternando momenti di grind estenuante a voragini in cui decine di upgrade vengono acquistati passivamente in blocco.

---

### 7.3 Saturazione Prematura dell'Emitter Cap Planetario e Ricerche Spreco
Le ricerche `EmitterMaxCap` aumentano la capienza teorica di emettitori (`EmitterCapResearchBonus`). Sommando tutti i bonus offerti dai 14 Tier:
$$\text{Cap Totale Ricerche} = 1 + 60 + 125 + 500 + 150 + 250 + 500 + 1500 + \dots = \mathbf{13.086 \text{ Emettitori}}$$

Nel codice (`GameManager.cs:633`):
```csharp
int researchEmitterCap = 1 + EmitterCapResearchBonus;
int planetCap = GetCurrentPlanetMaxCapacity();
EmitterCap = (planetCap > 0) ? Mathf.Min(researchEmitterCap, planetCap) : researchEmitterCap;
```
Tuttavia, i valori di capienza fisica cablati negli asset planetari (`Planet_*.asset`) sono:
- Pianeta 1: **700**
- Pianeta 2, 3, 5, 6: **1.000**
- Pianeta 4: **1.700**

#### L'Inutilità delle Ricerche dal Tier 4/6 in poi:
- Sul **Pianeta 1**, completando le sole ricerche di Tier 1 (+60), Tier 2 (+125) e Tier 3 (+500), il cap da ricerca raggiunge $686$. Qualsiasi ulteriore acquisto di cap in Tier 4, 5, 6..14 è **totalmente nullo**, sbattendo contro il muro di 700.
- Sui **Pianeti 2, 3, 5 e 6**, il cap di 1.000 viene saturato non appena si acquistano i primi livelli di Tier 5 ($1.086 > 1.000$).
- Dal Tier 6 al Tier 14, le ricerche di Emitter Cap costano cifre iperboliche (da $3.6 \times 10^{16}$ in Tier 6 fino a $5.8 \times 10^{76}$ in Tier 14). Il giocatore spende una quantità sterminata di energia per acquistare upgrade che conferiscono **esattamente 0 emettitori aggiuntivi**. Si tratta di una trappola economica silenziosa non segnalata dall'interfaccia.

---

### 7.4 La Muraglia Invalicabile del Pianeta 6: Il Salto di 28 Ordini di Grandezza
I requisiti di energia per sbloccare il viaggio verso il pianeta successivo (`requiredPlanetValue`, `PlanetData.cs`) sono:
- Pianeta 1 $\rightarrow$ 2: **$120$** ($1.2 \times 10^2$) $\implies$ Raggiungibile in 30 secondi.
- Pianeta 2 $\rightarrow$ 3: **$250.000$** ($2.5 \times 10^5$) $\implies$ Raggiungibile al Tier 2.
- Pianeta 3 $\rightarrow$ 4: **$2.0 \times 10^{15}$** $\implies$ Balzo di 10 ordini di grandezza.
- Pianeta 4 $\rightarrow$ 5: **$1.0 \times 10^{17}$** $\implies$ Aumento moderato ($50\times$).
- Pianeta 5 $\rightarrow$ 6: **$2.5 \times 10^{19}$** $\implies$ Aumento moderato ($250\times$).
- **Obiettivo Finale Pianeta 6:** $\mathbf{1.0 \times 10^{47} \text{ Energia!}}$

#### Analisi della Muraglia:
Il salto tra il requisito di sblocco di Pianeta 5 ($2.5 \times 10^{19}$) e il traguardo di Pianeta 6 ($1.0 \times 10^{47}$) ammonta a **28 ordini di grandezza ($10^{28}$)**.
Poiché a ogni cambio di pianeta le ricerche energetiche vengono azzerate (`PerformPlanetChangeReset`), il giocatore su Pianeta 5 deve ripartire da zero e completare ricerche fino al Tier 11/12 per riuscire ad accumulare $10^{47}$. Il ritmo di gioco, fino a quel momento scandito da transizioni regolari ogni poche ore, si schianta improvvisamente contro una muraglia invalicabile che interrompe bruscamente la progressione della campagna.

---

### 7.5 L'Inversione Illogica delle Distanze di Viaggio Interplanetario
Nelle specifiche di progetto (`project_context.md.txt:55`) viene espressamente prescritto:
> *"Deve esserci l'impressione che gli scenari si trovino a distanze sempre maggiori (per giustificare la crescita incrementale del tempo per raggiungere lo scenario successivo)."*

Confrontiamo i valori reali serializzati nel campo `travelDistance` dei pianeti (`Planet_*.asset`):
- Pianeta 1 $\rightarrow$ Pianeta 2: `travelDistance = 200` $\implies$ Tempo a velocità base (10): $20.0 \text{ secondi}$.
- Pianeta 2 $\rightarrow$ Pianeta 3: `travelDistance = 200` $\implies$ Tempo a velocità base: $20.0 \text{ secondi}$.
- Pianeta 3 $\rightarrow$ Pianeta 4: `travelDistance = 200` $\implies$ Tempo a velocità base: $20.0 \text{ secondi}$.
- Pianeta 4 $\rightarrow$ Pianeta 5: `travelDistance = 600` $\implies$ Tempo a velocità base: $60.0 \text{ secondi}$.
- **Pianeta 5 $\rightarrow$ Pianeta 6**: `travelDistance = 1` $\implies$ **Tempo a velocità base: 0.1 SECONDI!**
- **Pianeta 6 (Traguardo)**: `travelDistance = 1` $\implies$ **Tempo a velocità base: 0.1 SECONDI!**

La distanza verso il traguardo cosmico finale (la Singolarità Supermassiccia al centro della galassia) è stata impostata a $1$, rendendo il viaggio istantaneo ($0.1\text{s}$), mentre i primi tragitti locali richiedono decine di secondi. Questa incoerenza distrugge la sospensione dell'incredulità e l'epicità del viaggio conclusivo.

---

# 8. IMPATTO COMPLESSIVO SULLA GAME EXPERIENCE

### 8.1 Crisi d'Identità: Da Esperienza Zen/Idle a Clicker Frenetico
La combinazione dei disequilibri descritti trasforma radicalmente la natura del titolo:
- La promessa iniziale di un'avventura spaziale "Zen", contemplativa e idle viene ribaltata dalla schiacciante superiorità degli asteroidi: con un rapporto di guadagno attivo/passivo di $50:1$, il giocatore che intende progredire viene forzato a tenere lo sguardo fisso sullo schermo per colpire rapidamente ogni asteroide che passa, degradando l'esperienza a un frenetico "whack-a-mole".
- L'assenza della produzione di Iridio offline toglie ogni valore al modello di gioco asincrono.

### 8.2 Frustrazione da Tempi Morti e Progression Roadblocks
- I tempi di attesa delle sonde (fino a 4.5 ore per singolo settore T4) generano lunghi periodi di paralisi su un singolo slot, senza strumenti efficaci per mitigarli.
- Il Thermal Lock termico intrappola la produzione energetica al 5% di efficienza senza che il giocatore abbia chiari strumenti di feedback o di scarico termico, allungando i tempi di recupero di venti volte.
- La muraglia da 28 ordini di grandezza per il Pianeta 6 blocca improvvisamente l'avanzamento, facendo percepire il gioco come non finito o interrotto.

### 8.3 Disillusione del Giocatore di Fronte a Scelte Fittizie e Trappole Matematiche
Il giocatore scopre presto che molte delle sue decisioni di investimento sono puramente illusorie:
- Acquistare ricerche di Emitter Cap oltre il Tier 4 non aggiunge alcun emettitore.
- Finanziare il modulo `mod_vault` spende migliaia di prezioso Iridio senza alcun effetto pratico.
- Potenziare le teorie di sconto di Tier 3 oltre il livello 1 o investire nel Tier 4 è sprecato per via del clamp al 99%.
- Colonizzare avamposti spaziali consuma Iridio per generare stazioni incapaci di raggiungere i settori circostanti.
- Eseguire il prestigio quantistico cancella per sempre la nave a Iridio `Spaceship_3`.

---

### 8.4 Tabella Sinottica delle Anomalie e Gravità

| ID | Area Coinvolta | File e Linee di Riferimento | Descrizione dell'Anomalia | Impatto sul Gameplay | Gravità |
|---|---|---|---|---|---|
| **CR-01** | Produzione Energia | `GameManager.cs:224-232` | Rimozione di `Min(Gen, Logistics)`; incasso regolato solo da efficienza termica. | La logistica cessa di essere un collo di bottiglia economico. | **Critica** |
| **CR-02** | Termodinamica | `GameManager.cs:521-567` | *Thermal Lock Irreversibile*: $Q_{\text{in}} > Q_{\text{out}}$ per $P_{\text{raw}} \ge 1.5 L_{\text{cap}}$. Efficienza crolla al 5% perennemente. | Blocco del progresso energetico; incasso tagliato del 95%. | **Critica** |
| **CR-03** | Stoccaggio Offline | `GameManager.cs:1167-1287` | `HandleOfflineProgress()` non accumula l'Iridio passivo dei settori mappati. | Rendita passiva azzerata a gioco chiuso; frustrazione totale. | **Critica** |
| **CR-04** | Teorie Fisiche | `ResearchItem.cs:141`, `DroneManager.cs:488` | Clamp sconto al 99% con base $\ge 1.0$; Tier 3 Lv 2-3 e tutto Tier 4 inutili. | Upgrade trappola; annullamento del valore del Tier 4. | **Critica** |
| **CR-05** | Veicoli & Prestigio | `GameManager.cs:723` | Reset totale della flotta al prestigio, distruggendo 23.858 Iridio in `Spaceship_3`. | Perdita catastrofica di valuta hard irreversibile. | **Critica** |
| **CR-06** | Stazione Spaziale | `OrbitalStationManager.cs:568` | `case "mod_vault": break;` (No-Op completo da 9.075 Iridio). | Sink di risorse senza alcun ritorno di gameplay. | **Critica** |
| **CR-07** | Faucet Iridio | `AsteroidManager.cs:114`, `AsteroidEvent.cs:127` | 1 Click asteroide = 6 ore di rendita passiva; asteroidi dorati planetari assenti. | Sbilanciamento attivo/passivo 50:1; gioco idle svuotato. | **Alta** |
| **CR-08** | Tempi Sonde | `DroneManager.cs:504-518` | Tempi disaccoppiati da distanza; tempi morti fino a 4.5h per settore T4. | Paralisi del flusso delle missioni spaziali. | **Alta** |
| **CR-09** | Wormhole & Dyson | `DroneManager.cs:1473`, Settori | Nessun settore configurato come `RemoteStar`; Wormhole (-75% tempo) inerte. | Codice morto; impossibilità di ridurre i tempi lunghi. | **Alta** |
| **CR-10** | Curve di Ricerca | `ResearchData/12_res` vs `16_res` | Curve a fisarmonica: Tier 5 base 4 milioni di volte più economico di Tier 4 max. | Rottura della progressione; salti incongrui di difficoltà. | **Alta** |
| **CR-11** | Emitter Cap | `GameManager.cs:633`, `Planet_*.asset` | Ricerche Cap eccedono il tetto fisso dei pianeti (700-1000); Tier 6-14 sprecati. | Migliaia di livelli di ricerca energetica inutili. | **Alta** |
| **CR-12** | Requisiti Pianeti | `Planet_5.asset` vs `Planet_6.asset` | Salto di 28 ordini di grandezza ($10^{19} \rightarrow 10^{47}$) per il Pianeta 6. | Muro insormontabile a fine campagna. | **Alta** |
| **CR-13** | Avamposti Autonomi | `DroneManager.cs:1227, 1454` | Energia locale a 50 J/s e raggio a 0.5 AL isolano i settori T3 e T4. | Rete di colonizzazione autonoma non funzionante. | **Media** |
| **CR-14** | Teorie Mancanti | `PhysicalTheorySO.cs:5-19`, Settori | 3 BonusType fantasma (0 asset); `Theory_Cooling_01` non assegnata. | Contenuto incompleto e perk inottenibili. | **Media** |
| **CR-15** | Distanze Viaggio | `Planet_5.asset`, `Planet_6.asset` | Distanza di viaggio impostata a 1 (0.1s) per i pianeti finali. | Inversione logica dell'esperienza di viaggio. | **Bassa** |
| **CR-16** | Settore Iniziale | `Sector_P1_T1_01.asset` | Durata a 120s e resa a 13-18 Iridio (anomalia rispetto a T1_02 a 45s). | Curva di onboarding distorta. | **Bassa** |

---

# 9. PIANO OPERATIVO DI RACCOMANDAZIONI E PRIORITÀ DI GAME DESIGN

### 9.1 Matrice delle Priorità di Intervento (High / Medium / Low)

Le raccomandazioni operative sono strutturate in tre fasi progressive per preparare il terreno alla successiva fase di macro-bilanciamento numerico:
- **FASE 1: PRIORITÀ ALTA (High Priority - Immediate Bugfixes & Integrity)**: Risoluzione immediata delle falle che provocano perdita di dati, rotture critiche di loop o blocchi del codice.
- **FASE 2: PRIORITÀ MEDIA (Medium Priority - Structural Balancing & Pacing)**: Ricalibrazione delle formule matematiche, attenuazione delle curve a fisarmonica e riequilibrio delle sinergie.
- **FASE 3: PRIORITÀ BASSA (Low Priority - Polish, Content Completion & QoL)**: Rifinitura degli asset mancanti, coerenza narrativa delle distanze celesti e ritocco dell'onboarding.

---

### 9.2 Interventi di Massima Priorità (High Priority / Immediate Fixes)

#### 1. Ripristino dell'Accumulo di Iridio Passivo Offline
- **Azione**: Inserire in `GameManager.HandleOfflineProgress()` il calcolo della rendita passiva di Iridio per i settori colonizzati:
  ```csharp
  int totalPassivePerHour = DroneManager.Instance.GetTotalPassiveIridiumPerHour();
  if (totalPassivePerHour > 0)
  {
      double actualOfflineHours = Math.Min(secondsAway, MaxOfflineSeconds) / 3600.0;
      int offlineIridium = (int)(totalPassivePerHour * actualOfflineHours);
      if (offlineIridium > 0)
      {
          AddPureIridium(offlineIridium);
      }
  }
  ```

#### 2. Risoluzione della Riconciliazione Logistica e Thermal Lock
- **Azione**:
  - *Opzione Preferibile (Ritorno al Manifesto)*: Reintrodurre la formula `EffectiveIncomePerSec = BigDouble.Min(PotentialProductionWithButton, LogisticsCap) * ThermalEfficiency` e assicurare che il calore in ingresso dipenda dall'energia che *effettivamente tenta di transitare*:
    $$Q_{\text{in}} = f\left(\frac{P_{\text{eff}}}{L_{\text{cap}}}\right)$$
  - *Opzione Alternativa (Dinamica Termica Pura)*: Se si mantiene l'incasso non cappato rigidamente, fare in modo che quando l'efficienza termica cala al 5%, anche $Q_{\text{in}}$ scenda proporzionalmente, permettendo alla dissipazione naturale di raffreddare gradualmente la rete e ripristinare il flusso.
  - Aggiungere nel Tier 1 almeno una ricerca di logistica additiva per evitare il blocco iniziale.

#### 3. Correzione della Formula dei Perk di Sconto (Sostituzione del Clamp con Efficienza Asintotica)
- **Azione**: Sostituire la sottrazione lineare con tetto `System.Math.Clamp(discount, 0.0, 0.99)` con una divisione moltiplicativa asintotica priva di cap:
  $$\text{Costo Effettivo} = \frac{\text{Costo Base}}{1.0 + \text{BonusTeoria}}$$
  - Un bonus teorico di $+100\%$ ($1.0$) dimezza il costo ($50\%$).
  - Un bonus di $+300\%$ ($3.0$) riduce il costo a $1/4$ ($25\%$).
  - Un bonus di $+500\%$ ($5.0$) riduce il costo a $1/6$ ($16.6\%$).
  In questo modo non esiste alcun clamp artificiale, ogni livello di upgrade e ogni rarità dal Tier 1 al Tier 4 continuano a garantire un incremento percentuale tangibile e nessun costo si azzera.

#### 4. Protezione della Flotta a Iridio dal Prestigio Quantistico
- **Azione**: In `GameManager.cs:723`, escludere dal reset le navi acquistate con valuta Iridio (`currencyType == StationPieceCurrency.PureIridium` o `ship.id == "Spaceship_3"`):
  ```csharp
  if (spaceshipManager != null)
  {
      foreach(var ship in spaceshipManager.fleet)
      {
          if (ship.definition.currencyType != StationPieceCurrency.PureIridium)
              ship.currentLevel = 0;
      }
  }
  ```

#### 5. Implementazione del Modulo Stazione `mod_vault`
- **Azione**: Sostituire il `break;` in `OrbitalStationManager.cs:569` con un beneficio concreto proporzionale all'Iridio investito:
  - Ad esempio: $+20\%$ all'Iridio passivo orario dei settori per livello, oppure $+15\%$ alla resa in Iridio di tutti gli asteroidi per livello.

---

### 9.3 Interventi di Media Priorità (Medium Priority / Structural Balancing)

#### 6. Armonizzazione delle Curve di Costo delle Ricerche (Rimozione della Fisarmonica)
- **Azione**: Ricalibrare i costi base dei Tier Milestone 5 e 10 in `Assets/Resources/ResearchData/`:
  - `16_res_t5_prod`: Costo base elevato da $5.0 \times 10^9$ a $5.0 \times 10^{16}$ (garantendo continuità rispetto alla chiusura del Tier 4 a $2.0 \times 10^{16}$).
  - `36_res_t10_prod`: Costo base elevato da $1.0 \times 10^{37}$ a $5.0 \times 10^{42}$ (garantendo continuità rispetto al Tier 9).

#### 7. Riconversione o Estensione dell'Emitter Cap Planetario
- **Azione**: Modificare la logica in `GameManager.cs:633`:
  - Se `researchEmitterCap > planetCap`, l'eccedenza non viene cestinata ma convertita in un moltiplicatore di efficienza o densità energetica:
    $$\text{Bonus Sovracapacità} = 1.0 + \left( \frac{\text{researchEmitterCap} - \text{planetCap}}{\text{planetCap}} \times 0.25 \right)$$
  - In alternativa, scalare la capienza massima dei pianeti avanzati (es. P2: 2.500, P3: 5.000, P4: 10.000, P5: 25.000, P6: 50.000).

#### 8. Raccordo Logaritmico dei Requisiti Planetari (Smussamento della Muraglia $10^{47}$)
- **Azione**: Rimodulare la progressione di `requiredPlanetValue` in `PlanetData.cs` secondo una scala geometrica armoniosa:
  $$\text{P1}: 10^3 \quad\longrightarrow\quad \text{P2}: 10^7 \quad\longrightarrow\quad \text{P3}: 10^{14} \quad\longrightarrow\quad \text{P4}: 10^{22} \quad\longrightarrow\quad \text{P5}: 10^{31} \quad\longrightarrow\quad \text{P6}: 10^{40}$$
  eliminando il salto sproporzionato di 28 ordini di grandezza in un unico passaggio.

#### 9. Riconnessione Cinematica dei Tempi di Volo e Sblocco Wormhole
- **Azione**:
  - Calcolare la durata di volo in funzione della distanza:
    $$T_{\text{base}} = T_{\min} + (\text{distanceLightYears} \times k_{\text{warp}})$$
  - Aumentare il livello massimo del modulo `mod_logistics` nella stazione spaziale da 5 a 10 (o portare la riduzione al $10\%$ per livello) per permettere un abbattimento effettivo dei tempi fino al $50\%$.
  - Assegnare ad almeno un settore per pianeta il tipo `SectorCelestialType.RemoteStar`, rendendo finalmente sbloccabile la meccanica del Wormhole (riduzione $-75\%$ sui viaggi lunghi).

#### 10. Riequilibrio del Faucet Iridio: Buff Passivo Sonde e Floor Asteroidi
- **Azione**:
  - Aumentare la rendita passiva oraria dei settori completati di circa 5–10 volte (es. Tier 1: 5–15 Iri/h; Tier 2: 25–50 Iri/h; Tier 3: 100–250 Iri/h; Tier 4: 500–1.000 Iri/h).
  - Imporre un tempo minimo invalicabile di spawn per gli asteroidi (hard floor a non meno di 6–8 secondi), prevenendo il flood degenerativo da 39.000 Iridio/ora.
  - Correggere `AsteroidManager.SpawnAsteroid()` abilitando una probabilità del $10\%$ per l'asteroide dorato planetario (`isGolden = true`).

---

### 9.4 Interventi di Bassa Priorità (Low Priority / Polish & QoL)

#### 11. Riscalatura e Connettività Topologica degli Avamposti Autonomi
- **Azione**:
  - Legare `localEnergyPerSec` alla produzione del pianeta o fissare un tasso percentuale (es. $2\%$ del costo della sonda al secondo).
  - Scalare il raggio dell'avamposto per tier ($0.5 \text{ AL}$ per T1, $1.5 \text{ AL}$ per T2, $3.0 \text{ AL}$ per T3, $5.0 \text{ AL}$ per T4), ripristinando la continuità della rete tra settori T3 e T4.

#### 12. Correzione delle Distanze di Viaggio Interplanetario
- **Azione**: Modificare il campo `travelDistance` negli asset dei pianeti per ristabilire l'epicità del viaggio:
  - $\text{P1}\rightarrow\text{P2}: 200 \quad|\quad \text{P2}\rightarrow\text{P3}: 500 \quad|\quad \text{P3}\rightarrow\text{P4}: 1.500 \quad|\quad \text{P4}\rightarrow\text{P5}: 5.000 \quad|\quad \text{P5}\rightarrow\text{P6}: 20.000$

#### 13. Creazione degli Asset Teoria Mancanti e Assegnazione di `Theory_Cooling_01`
- **Azione**:
  - Assegnare `Theory_Cooling_01` a un settore di Tier 2 caldo (es. `Sector_P1_T2_02 Fronte di Radiazione Solare`).
  - Creare gli asset ScriptableObject per i tre BonusType orfani (`StorageCapacity`, `EmitterGrowthSpeed`, `ScientificNodesGain`).
  - Assegnare una teoria base esclusiva a `Sector_P1_T1_01`.

#### 14. Rettifica del Settore Introduttivo (`Sector_P1_T1_01`)
- **Azione**: Riportare i valori di `Sector_P1_T1_01.asset` a `durationSeconds = 30` e `minIridium = 1, maxIridium = 2`, restituendo fluidità alla fase iniziale di onboarding.

---

### 9.5 Schema Preparatorio al Macro-Bilanciamento Numerico

A valle della risoluzione dei bug architetturali e strutturali (Fase 1 e Fase 2), il macro-bilanciamento potrà operare su curve continue e prevedibili governate dal seguente set di equazioni guida:

```
[PROGRESSIONE ENERGETICA ARMONIZZATA]
  Emitter Growth:       N(t) = N_0 + (0.30 * t)   [Cap: P1=700 .. P6=50.000]
  Income Effettivo:     Income(t) = Min(RawProduction(t), LogisticsCap(t)) * Eta(T)
  Ricerche Cost:        Cost(Tier, L) = BaseCost(Tier) * (1.15 + 0.05 * Tier)^L
  Target Pianeta (k):   RequiredEnergy(k) = 10^(2 + 6*k)  [Progressione Monotona Pulita]

[CIRCUITO DELL'IRIDIO SOSTENIBILE]
  Rendita Passiva P1:   ~350 Iridio/ora (Completamento 11 settori)
  Rendita Passiva P6:   ~15.000 Iridio/ora
  Offline Retention:    100% dell'Iridio orario fino a 8 ore (Cap estendibile a 24h)
  Sinks Totali Ribil.:  ~15.000 - 20.000 Iridio cumulativi per l'intera campagna
  Gameplay Attivo:      Asteroidi a 1.500 - 3.500 Iri/ora (Boost 3x rispetto all'idle, non 50x)
```

Questo modello ristabilisce la piena coerenza con la visione "Zen Idle" di *Space Inc.*: il giocatore attivo viene premiato con sessioni di gioco piacevoli e stimolanti, mentre il giocatore idle ritrova un senso di crescita costante, progressione gratificante e assenza di trappole matematiche o tempi morti ingiustificati.
