using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BreakInfinity;
using UnityEditor;
using UnityEngine;

public static class MasterBalanceApplierTool
{
    public struct ResearchPresetEntry
    {
        public string id;
        public string title;
        public string description;
        public int tier;
        public ResearchType type;
        public ResearchTarget target;
        public double bonusValue;
        public bool isExponentialBonus;
        public double baseCostMantissa;
        public long baseCostExponent;
        public float costFactor;
        public int maxLevel;

        public BigDouble GetBaseCost() => new BigDouble(baseCostMantissa, baseCostExponent);

        public BigDouble GetCostAtLevel(int level)
        {
            if (level <= 0) return GetBaseCost();
            return GetBaseCost() * BigDouble.Pow(costFactor, level);
        }
    }

    public struct SectorPresetEntry
    {
        public string id;
        public string fixedEnergyCost;
        public string colonizationEnergyCost;
        public int durationSeconds;
        public int requiredScans;
        public int requiredColonizationProbes;
        public string localEnergyPerSec;
        public int minIridiumPerScan;
        public int maxIridiumPerScan;
        public int colonizationIridiumCost;
        public int colonyShipmentIridiumAmount;
        public int passiveIridiumPerHour;
        public int minDataDrops;
        public int maxDataDrops;
        public (string theoryId, int weight)[] theoryPool;
    }

    public struct TheoryPresetEntry
    {
        public string id;
        public string theoryName;
        public string discoveryLog;
        public TheoryRarity rarity;
        public int dropWeight;
        public int baseDataRequired;
        public int baseIridiumCost;
        public TheoryBonusType bonusType;
        public double baseBonusValue;
        public double bonusPerLevel;
        public string iconAssetPath;
    }

    private const string ResearchDataFolder = "Assets/Resources/ResearchData";
    private const string ResearchIconsFolder = "Assets/Resources/Icons/Research_Icons";
    private const string TheoriesDataFolder = "Assets/Resources/Physical_Theory";
    private const string UniversalSectorsFolder = "Assets/Resources/Sectors/Universal";
    private const string CoreSystemsPrefabPath = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";

    private static readonly string[] DeprecatedOfflineResearchPaths = new[]
    {
        "Assets/Resources/ResearchData/11_res_t3_off.asset",
        "Assets/Resources/ResearchData/23_res_t6_off.asset",
        "Assets/Resources/ResearchData/31_res_t8_off.asset",
        "Assets/Resources/ResearchData/43_res_t11_off.asset",
        "Assets/Resources/ResearchData/55_res_t14_off.asset",
        "Assets/Resources/ResearchData/03c_res_t1_log.asset",
        "Assets/Resources/ResearchData/05_res_t2_prod.asset",
        "Assets/Resources/ResearchData/06_res_t2_log.asset",
        "Assets/Resources/ResearchData/16_res_t5_prod.asset",
        "Assets/Resources/ResearchData/18_res_t5_log.asset",
        "Assets/Resources/ResearchData/28_res_t8_prod.asset",
        "Assets/Resources/ResearchData/30_res_t8_log.asset",
        "Assets/Resources/ResearchData/40_res_t11_prod.asset",
        "Assets/Resources/ResearchData/42_res_t11_log.asset",
        "Assets/Resources/ResearchData/44_res_t12_prod.asset",
        "Assets/Resources/ResearchData/46_res_t12_log.asset",
        "Assets/Resources/ResearchData/48_res_t13_prod.asset",
        "Assets/Resources/ResearchData/50_res_t13_log.asset",
    };

    public static ResearchPresetEntry[] GetResearchPresets()
    {
        return new[]
        {
            // --- TIER 1 ---
            R("01_res_t1_prod",  "Efficienza Nanobot",          "Aumenta la produzione di energia del +25% per livello.", 1, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 0.25, false, 1.8, -1, 1.30f, 32),
            R("02_res_t1_cap",   "Protocolli di Espansione",    "Aumenta il limite massimo di Emitter di +2 per livello.", 1, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 2.0, false, 4.0, -1, 1.29f, 30),
            R("03_res_t1_click", "Sovraccarico Manuale",        "Potenzia il moltiplicatore dell'Energy Button (+0.10x per livello).", 1, ResearchType.Additive, ResearchTarget.ClickPower, 0.10, false, 4.0, 0, 1.70f, 8),
            R("03b_res_t1_cool", "Dissipatori Passivi",         "Potenzia la dissipazione termica di base (+0.00025/s per livello).", 1, ResearchType.Additive, ResearchTarget.CoolingCapacity, 0.00025, false, 6.0, 0, 1.50f, 10),
            R("03c_res_t1_log",  "Condotti di Trasporto",       "Aumenta la capacità logistica di +4 per livello.", 1, ResearchType.Additive, ResearchTarget.LogisticsCapacity, 4.0, false, 1.5, 0, 1.35f, 15),

            // --- TIER 2 ---
            R("04_res_t2_cap",   "Cupole Geodetiche",           "Aumenta il limite massimo di Emitter di +5 per livello.", 2, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 5.0, false, 2.5, 2, 1.22f, 25),
            R("07_res_t2_speed", "Sciame Replicante",           "Accelera la generazione passiva di nuovi Emitter (+0.020/s per livello).", 2, ResearchType.Additive, ResearchTarget.EmitterProductionSpeed, 0.02, false, 2.5, 2, 1.65f, 10),
            R("07b_res_t2_hyb",  "Sinergia Quantistica",        "Moltiplica ESPONENZIALMENTE produzione e logistica (x1.45 per livello).", 2, ResearchType.Multiplier, ResearchTarget.ProductionAndLogistics, 1.45, true, 2.5, 2, 1.24f, 9),

            // --- TIER 3 ---
            R("08_res_t3_cap",   "Anelli Orbitali",             "Aumenta il limite massimo di Emitter di +10 per livello.", 3, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 10.0, false, 2.5, 4, 1.26f, 25),
            R("09_res_t3_prod",  "Reattori a Materia Oscura",   "Aumenta la produzione globale del +20% per livello.", 3, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 0.20, false, 3.0, 4, 1.20f, 32),
            R("09b_res_t3_long_prod", "Ottimizzazione Molecolare", "Micro-miglioramenti continui: +10% produzione per livello (50 livelli).", 3, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 0.10, false, 2.2, 4, 1.13f, 50),
            R("10_res_t3_log",   "Logistica a Wormhole",        "Aumenta la capacità logistica del +200% per livello.", 3, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 2.00, false, 2.0, 4, 1.19f, 31),
            R("11_res_t3_cool",  "Radiatori a Elio Liquido",    "Potenzia la dissipazione termica criogenica (+0.0005/s per livello).", 3, ResearchType.Additive, ResearchTarget.CoolingCapacity, 0.0005, false, 2.5, 4, 1.80f, 10),

            // --- TIER 4 ---
            R("12_res_t4_prod",  "Sintesi Antimateria",         "Aumenta la produzione globale del +50% per livello.", 4, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 0.50, false, 6.0, 6, 1.21f, 30),
            R("13_res_t4_cap",   "Ingegneria Planetaria",       "Aumenta il limite di Emitter di +15 per livello.", 4, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 15.0, false, 8.0, 6, 1.38f, 15),
            R("14_res_t4_log",   "Logistica a Singolarità",     "Aumenta la capacità logistica del +350% per livello.", 4, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 3.50, false, 5.0, 6, 1.21f, 28),
            R("15_res_t4_click", "Sovraccarico Neurale",        "Potenzia il moltiplicatore dell'Energy Button (+0.10x per livello).", 4, ResearchType.Additive, ResearchTarget.ClickPower, 0.10, false, 1.0, 7, 1.75f, 10),

            // --- TIER 5 (Milestone) ---
            R("17_res_t5_cap",   "Megastrutture",               "Aumenta il limite di Emitter di +25 per livello.", 5, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 25.0, false, 2.0, 9, 1.65f, 12),
            R("19_res_t5_speed", "Matrici Auto-Replicanti",     "Accelera la generazione passiva di Emitter (+0.015/s per livello).", 5, ResearchType.Additive, ResearchTarget.EmitterProductionSpeed, 0.015, false, 1.2, 9, 1.85f, 10),
            R("19b_res_t5_hyb",  "Risonanza di Campo",          "Moltiplica ESPONENZIALMENTE produzione e logistica (x1.25 per livello).", 5, ResearchType.Multiplier, ResearchTarget.ProductionAndLogistics, 1.25, true, 1.5, 9, 1.32f, 7),

            // --- TIER 6 ---
            R("20_res_t6_prod",  "Dyson Swarm",                 "Aumenta la produzione globale del +14% per livello.", 6, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 0.14, false, 3.9, 11, 1.175f, 36),
            R("21_res_t6_cap",   "Colonizzazione Crostale",     "Aumenta il limite di Emitter di +50 per livello.", 6, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 50.0, false, 6.0, 11, 1.65f, 10),
            R("22_res_t6_log",   "Fasce di Trasporto",          "Aumenta la capacità logistica del +25% per livello.", 6, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 0.25, false, 3.0, 11, 1.175f, 35),
            R("23_res_t6_cool",  "Scambiatori Criogenici",      "Dissipazione criogenica ad alta portata (+0.00075/s per livello).", 6, ResearchType.Additive, ResearchTarget.CoolingCapacity, 0.00075, false, 4.8, 11, 1.68f, 10),

            // --- TIER 7 ---
            R("24_res_t7_prod",  "Reattori a Stringhe Cosmiche","Aumenta la produzione globale del +17% per livello.", 7, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 0.17, false, 5.28, 13, 1.17f, 37),
            R("25_res_t7_cap",   "Ingegneria Galattica",        "Aumenta il limite di Emitter di +75 per livello.", 7, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 75.0, false, 7.92, 13, 1.38f, 18),
            R("26_res_t7_log",   "Ponti di Einstein-Rosen",     "Aumenta la capacità logistica del +25% per livello.", 7, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 0.25, false, 4.40, 13, 1.17f, 36),
            R("26b_res_t7_long_log", "Rotte Subspaziali Continue", "Micro-miglioramenti continui: +2.2% logistica per livello (50 livelli).", 7, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 0.022, false, 5.00, 13, 1.15f, 50),
            R("27_res_t7_speed", "Forgia di Materia Oscura",    "Accelera la generazione passiva di Emitter (+0.015/s per livello).", 7, ResearchType.Additive, ResearchTarget.EmitterProductionSpeed, 0.015, false, 6.16, 13, 1.85f, 10),

            // --- TIER 8 ---
            R("29_res_t8_cap",   "Colonizzazione di Ammassi",   "Aumenta il limite di Emitter di +100 per livello.", 8, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 100.0, false, 7.56, 16, 1.90f, 11),
            R("31_res_t8_cool",  "Condensatori Sub-Zero",       "Estrae calore in eccesso tramite condensazione quantistica (+0.00125/s per livello).", 8, ResearchType.Additive, ResearchTarget.CoolingCapacity, 0.00125, false, 6.48, 16, 1.85f, 10),
            R("31b_res_t8_hyb",  "Matrice Simbiotica",          "Moltiplica ESPONENZIALMENTE produzione e logistica (x1.20 per livello).", 8, ResearchType.Multiplier, ResearchTarget.ProductionAndLogistics, 1.20, true, 5.00, 16, 1.26f, 13),

            // --- TIER 9 ---
            R("32_res_t9_prod",  "Raccolto a Falso Vuoto",      "Aumenta la produzione globale del +18.5% per livello.", 9, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 0.185, false, 3.50, 20, 1.22f, 39),
            R("33_res_t9_cap",   "Imperio Universale",          "Aumenta il limite di Emitter di +100 per livello.", 9, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 100.0, false, 5.00, 20, 1.75f, 13),
            R("34_res_t9_log",   "Warp Multi-Versale",          "Aumenta la capacità logistica del +25% per livello.", 9, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 0.25, false, 2.50, 20, 1.165f, 54),
            R("35_res_t9_click", "Piegatura del Tessuto Spaziale", "Potenzia il moltiplicatore dell'Energy Button (+0.10x per livello).", 9, ResearchType.Additive, ResearchTarget.ClickPower, 0.10, false, 6.25, 20, 1.72f, 12),

            // --- TIER 10 (Milestone) ---
            R("36_res_t10_prod", "Generatore di Entropia",      "Moltiplica ESPONENZIALMENTE la produzione (x1.44 per livello).", 10, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 1.44, true, 3.50, 23, 2.40f, 5),
            R("37_res_t10_cap",  "Punto Omega",                 "Aumenta il limite di Emitter di +125 per livello.", 10, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 125.0, false, 5.00, 23, 1.80f, 10),
            R("38_res_t10_log",  "Rete Logistica Divina",       "Moltiplica ESPONENZIALMENTE la logistica (x1.60 per livello).", 10, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 1.60, true, 2.50, 23, 2.40f, 5),
            R("39_res_t10_speed","Creazione Ex Nihilo",         "Accelera la generazione passiva di Emitter (+0.015/s per livello).", 10, ResearchType.Additive, ResearchTarget.EmitterProductionSpeed, 0.015, false, 3.00, 23, 1.85f, 10),

            // --- TIER 11 ---
            R("41_res_t11_cap",  "Dominio del Multiverso",      "Aumenta il limite di Emitter di +150 per livello.", 11, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 150.0, false, 1.65, 26, 1.85f, 10),
            R("43_res_t11_cool", "Pozzi Termici Quantistici",   "Dissipazione termodinamica avanzata nel vuoto (+0.0025/s per livello).", 11, ResearchType.Additive, ResearchTarget.CoolingCapacity, 0.0025, false, 1.35, 26, 1.90f, 10),
            R("43b_res_t11_hyb", "Accoppiamento Singolare",     "Moltiplica ESPONENZIALMENTE produzione e logistica (x1.25 per livello).", 11, ResearchType.Multiplier, ResearchTarget.ProductionAndLogistics, 1.25, true, 1.50, 26, 1.24f, 16),

            // --- TIER 12 ---
            R("45_res_t12_cap",  "Espansione Oltre-Mondo",      "Aumenta il limite di Emitter di +200 per livello.", 12, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 200.0, false, 4.84, 29, 2.15f, 8),
            R("46b_res_t12_long_hyb", "Raffinamento Cronale",   "Micro-miglioramenti continui: +20% produzione e logistica per livello (50 livelli).", 12, ResearchType.Multiplier, ResearchTarget.ProductionAndLogistics, 0.20, false, 3.00, 29, 1.14f, 50),
            R("47_res_t12_click","Intervento del Creatore",     "Potenzia il moltiplicatore dell'Energy Button (+0.15x per livello).", 12, ResearchType.Additive, ResearchTarget.ClickPower, 0.15, false, 6.16, 29, 1.85f, 10),

            // --- TIER 13 ---
            R("49_res_t13_cap",  "Densità Infinita",            "Aumenta il limite di Emitter di +200 per livello.", 13, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 200.0, false, 2.20, 32, 1.98f, 9),
            R("51_res_t13_speed","Evoluzione Spontanea",        "Accelera la generazione passiva di Emitter (+0.010/s per livello).", 13, ResearchType.Additive, ResearchTarget.EmitterProductionSpeed, 0.010, false, 1.98, 32, 2.45f, 7),
            R("51b_res_t13_hyb", "Armonia Universale",          "Moltiplica ESPONENZIALMENTE produzione e logistica (x1.20 per livello).", 13, ResearchType.Multiplier, ResearchTarget.ProductionAndLogistics, 1.20, true, 1.50, 32, 1.24f, 16),

            // --- TIER 14 (Milestone) ---
            R("52_res_t14_prod", "Il Fine Ultimo",              "Moltiplica ESPONENZIALMENTE la produzione (x1.32 per livello).", 14, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 1.32, true, 6.15, 36, 3.20f, 5),
            R("53_res_t14_cap",  "Orizzonte degli Eventi",      "Aumenta il limite di Emitter di +250 per livello.", 14, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 250.0, false, 8.20, 36, 3.20f, 5),
            R("54_res_t14_log",  "Singolarità Perfetta",        "Moltiplica ESPONENZIALMENTE la logistica (x1.60 per livello).", 14, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 1.60, true, 4.10, 36, 3.10f, 5),
        };
    }

    public static TheoryPresetEntry[] GetTheoryPresets()
    {
        const string ICO_INCOME = "Assets/Resources/Icons/Artifacts_Icons/lambda.png";
        const string ICO_LOGISTIC = "Assets/Resources/Icons/Artifacts_Icons/delta 1.png";
        const string ICO_OFFLINE = "Assets/Resources/Icons/Artifacts_Icons/alpha.png";
        const string ICO_AST_FREQ = "Assets/Resources/Icons/Artifacts_Icons/gamma.png";
        const string ICO_AST_REW = "Assets/Resources/Icons/Artifacts_Icons/epsilon.png";
        const string ICO_RES_DISC = "Assets/Resources/Icons/Artifacts_Icons/eta.png";
        const string ICO_SPACE_DISC = "Assets/Resources/Icons/Artifacts_Icons/omega.png";
        const string ICO_DRONE_DISC = "Assets/Resources/Icons/Artifacts_Icons/theta.png";
        const string ICO_COOLING = "Assets/Resources/Icons/Artifacts_Icons/lambda.png";
        const string ICO_EMITTER_GROW = "Assets/Resources/Icons/Artifacts_Icons/rho.png";
        const string ICO_PROBE_DUR = "Assets/Resources/Icons/clock.png";
        const string ICO_PROBE_REW = "Assets/Resources/Icons/Artifacts_Icons/beta.png";
        const string ICO_TAP_EFF = "Assets/Resources/Icons/Artifacts_Icons/zeta.png";
        const string ICO_EMITTER_CAP = "Assets/Resources/Icons/Artifacts_Icons/blackboard.png";
        const string ICO_SCI_NODES = "Assets/Resources/Icons/Scientific_Node.png";

        return new[]
        {
            // --- GLOBAL INCOME (x5 / x30 / x400 / x5000 a Lv.3) ---
            T("Theory_Income_01", "Gravitazione di base", "La comprensione di base della gravitazione dei corpi celesti.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.GlobalIncome, 1.0, 1.5, ICO_INCOME),
            T("Theory_Income_02", "Gravitazione avanzata", "Modelli relativistici di compressione energetica nei pozzi gravitazionali.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.GlobalIncome, 9.0, 10.0, ICO_INCOME),
            T("Theory_Income_03", "Gravitazione rivoluzionaria", "Accoppiamento quantistico tra massa planetaria ed estrazione del vuoto.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.GlobalIncome, 99.0, 150.0, ICO_INCOME),
            T("Theory_Income_04", "Gravitazione unificata", "Sintesi finale della gravità quantistica per la produzione energetica stellare.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.GlobalIncome, 999.0, 2000.0, ICO_INCOME),

            // --- LOGISTICS CAP (x6 / x36 / x500 / x8000 a Lv.3) ---
            T("Theory_Logistic_01", "Logistica di base", "Ottimizzazione delle rotte sub-orbitali per i droni energetici.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.LogisticsCap, 1.5, 1.75, ICO_LOGISTIC),
            T("Theory_Logistic_02", "Logistica avanzata", "Reti di telemetria predittiva per il trasporto energetico ad alta densità.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.LogisticsCap, 11.0, 12.0, ICO_LOGISTIC),
            T("Theory_Logistic_03", "Logistica rivoluzionaria", "Condotti subspaziali coerenti per il trasferimento simultaneo su scala planetaria.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.LogisticsCap, 119.0, 190.0, ICO_LOGISTIC),
            T("Theory_Logistic_04", "Logistica unificata", "Topologia wormhole a capacità quasi infinita tra emettitori e stazione.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.LogisticsCap, 1499.0, 3250.0, ICO_LOGISTIC),

            // --- SPACECRAFT & TRAVEL DISCOUNT (x2.5 / x10 / x80 / x1000 a Lv.3) ---
            T("Theory_Spacecraft_Discount_01", "Ingegneria spaziale di base", "Progettazione strutturale leggera per ridurre le soglie di salto.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.SpacecraftAndTravelDiscount, 0.5, 0.5, ICO_SPACE_DISC),
            T("Theory_Spacecraft_Discount_02", "Ingegneria spaziale avanzata", "Propulsione ionica ad alto impulso per abbattere i requisiti di transito.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.SpacecraftAndTravelDiscount, 3.0, 3.0, ICO_SPACE_DISC),
            T("Theory_Spacecraft_Discount_03", "Ingegneria spaziale rivoluzionaria", "Metamateriali di curvatura per aprire varchi planetari a costo ridotto.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.SpacecraftAndTravelDiscount, 19.0, 30.0, ICO_SPACE_DISC),
            T("Theory_Spacecraft_Discount_04", "Ingegneria spaziale unificata", "Geodesiche spazio-temporali esatte: riduce drasticamente la soglia di Vespera.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.SpacecraftAndTravelDiscount, 199.0, 400.0, ICO_SPACE_DISC),

            // --- RESEARCH COST DISCOUNT (x2.5 / x10 / x80 / x1000 a Lv.3) ---
            T("Theory_Research_cost_discount_01", "Euristica epistemologica di base", "Metodi di inferenza rapida per ridurre l'energia richiesta dalle ricerche.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.ResearchCostDiscount, 0.5, 0.5, ICO_RES_DISC),
            T("Theory_Research_cost_discount_02", "Euristica epistemologica avanzata", "Simulazioni neurali parallele che tagliano i costi sperimentali.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.ResearchCostDiscount, 3.0, 3.0, ICO_RES_DISC),
            T("Theory_Research_cost_discount_03", "Euristica epistemologica rivoluzionaria", "Calcolo quantistico predittivo su reti di dati cosmologici.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.ResearchCostDiscount, 19.0, 30.0, ICO_RES_DISC),
            T("Theory_Research_cost_discount_04", "Euristica epistemologica unificata", "Formalismo universale della conoscenza: abbatte i costi fino ai Tier finali.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.ResearchCostDiscount, 199.0, 400.0, ICO_RES_DISC),

            // --- EMITTER CAP (NUOVA - x2.5 / x7 / x30 / x200 a Lv.3) ---
            T("Theory_Emitter_Cap_01", "Reticoli Orbitali di Base", "Espande la densità di posizionamento degli emettitori sulla crosta.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.EmitterCap, 0.5, 0.5, ICO_EMITTER_CAP),
            T("Theory_Emitter_Cap_02", "Reticoli Orbitali Avanzati", "Architetture geodetiche multilivello per aumentare il cap massimo di emettitori.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.EmitterCap, 2.0, 2.0, ICO_EMITTER_CAP),
            T("Theory_Emitter_Cap_03", "Reticoli Orbitali Rivoluzionari", "Compressione spaziale delle griglie energetiche su scala continentale.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.EmitterCap, 9.0, 10.0, ICO_EMITTER_CAP),
            T("Theory_Emitter_Cap_04", "Reticoli Orbitali Unificati", "Matrici olografiche planetarie per moltiplicare esponenzialmente il cap emettitori.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.EmitterCap, 39.0, 80.0, ICO_EMITTER_CAP),

            // --- TAP EFFICIENCY (NUOVA - potenza pulsante & -calore) ---
            T("Theory_Tap_Efficiency_01", "Risonanza Manuale di Base", "Sincronizza il condensatore del pulsante energia riducendo la dispersione termica.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.TapEfficiency, 0.5, 0.5, ICO_TAP_EFF),
            T("Theory_Tap_Efficiency_02", "Risonanza Manuale Avanzata", "Amplifica il picco di sovraccarico controllato contenendo il surriscaldamento.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.TapEfficiency, 2.0, 2.0, ICO_TAP_EFF),
            T("Theory_Tap_Efficiency_03", "Risonanza Manuale Rivoluzionaria", "Iniezione di flusso coerente ad altissimo rendimento e quasi nullo stress termico.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.TapEfficiency, 9.0, 10.0, ICO_TAP_EFF),
            T("Theory_Tap_Efficiency_04", "Risonanza Manuale Unificata", "Accoppiamento perfetto tra impulso manuale e griglia planetaria senza deriva termica.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.TapEfficiency, 39.0, 80.0, ICO_TAP_EFF),

            // --- EMITTER SPAWN RATE / GROWTH SPEED (NUOVA - x2.5 / x6 / x16 / x46 a Lv.3) ---
            T("Theory_Emitter_Growth_01", "Auto-Replicazione di Base", "Accelera l'assemblaggio automatico di nuovi emettitori planetari.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.EmitterGrowthSpeed, 0.5, 0.5, ICO_EMITTER_GROW),
            T("Theory_Emitter_Growth_02", "Auto-Replicazione Avanzata", "Sciami costruttori coordinati per popolare rapidamente i nuovi pianeti.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.EmitterGrowthSpeed, 2.0, 1.5, ICO_EMITTER_GROW),
            T("Theory_Emitter_Growth_03", "Auto-Replicazione Rivoluzionaria", "Sintesi molecolare parallela ad altissima velocità di deposizione.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.EmitterGrowthSpeed, 5.0, 5.0, ICO_EMITTER_GROW),
            T("Theory_Emitter_Growth_04", "Auto-Replicazione Unificata", "Fabbricazione quantistica istantanea di nodi emettitori su scala globale.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.EmitterGrowthSpeed, 15.0, 15.0, ICO_EMITTER_GROW),

            // --- PROBE DURATION (NUOVA - snapshot al lancio) ---
            T("Theory_Probe_Duration_01", "Telemetria FTL di Base", "Ottimizza le finestre di accelerazione delle sonde al momento del lancio.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.ProbeDuration, 0.25, 0.15, ICO_PROBE_DUR),
            T("Theory_Probe_Duration_02", "Telemetria FTL Avanzata", "Correzioni relativistiche pre-lancio per ridurre drasticamente i tempi di volo.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.ProbeDuration, 0.50, 0.25, ICO_PROBE_DUR),
            T("Theory_Probe_Duration_03", "Telemetria FTL Rivoluzionaria", "Micro-corridoi iperspaziali calcolati al decollo per rotte interstellari rapide.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.ProbeDuration, 1.00, 0.50, ICO_PROBE_DUR),
            T("Theory_Probe_Duration_04", "Telemetria FTL Unificata", "Navigazione metrica istantanea: comprime al minimo la durata di ogni missione sonda.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.ProbeDuration, 2.00, 1.00, ICO_PROBE_DUR),

            // --- PROBE REWARD (NUOVA - Iridio + Dati sonde) ---
            T("Theory_Probe_Reward_01", "Spettroscopia Sonde di Base", "Aumenta l'estrazione di Iridio Puro e pacchetti Dati per ogni spedizione.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.ProbeReward, 0.25, 0.25, ICO_PROBE_REW),
            T("Theory_Probe_Reward_02", "Spettroscopia Sonde Avanzata", "Sensori multi-banda per massimizzare Iridio e archivi scientifici recuperati.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.ProbeReward, 0.60, 0.40, ICO_PROBE_REW),
            T("Theory_Probe_Reward_03", "Spettroscopia Sonde Rivoluzionaria", "Estrazione profonda ad alta resa di Iridio Puro e pacchetti dati multipli.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.ProbeReward, 1.20, 0.65, ICO_PROBE_REW),
            T("Theory_Probe_Reward_04", "Spettroscopia Sonde Unificata", "Raffinamento quantistico in volo: moltiplica Iridio e Dati ottenuti dalle sonde.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.ProbeReward, 2.00, 1.00, ICO_PROBE_REW),

            // --- SCIENTIFIC NODES GAIN (Asset aggiunti per enum esistente) ---
            T("Theory_Scientific_Nodes_01", "Coerenza Quantistica di Base", "Aumenta i Nodi Quantistici estratti durante il Reset Quantistico.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.ScientificNodesGain, 0.25, 0.25, ICO_SCI_NODES),
            T("Theory_Scientific_Nodes_02", "Coerenza Quantistica Avanzata", "Preserva una frazione maggiore di entropia informazionale attraverso i cicli.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.ScientificNodesGain, 0.60, 0.40, ICO_SCI_NODES),
            T("Theory_Scientific_Nodes_03", "Coerenza Quantistica Rivoluzionaria", "Amplifica la risonanza cronale per moltiplicare i Nodi Quantistici al reset.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.ScientificNodesGain, 1.50, 1.00, ICO_SCI_NODES),
            T("Theory_Scientific_Nodes_04", "Coerenza Quantistica Unificata", "Memoria cosmologica assoluta: massimizza i Nodi Quantistici generati ad ogni rinascita.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.ScientificNodesGain, 3.00, 2.00, ICO_SCI_NODES),

            // --- DRONE COST DISCOUNT (x2.5 / x7 / x30 / x200 a Lv.3) ---
            T("Theory_Drone_cost_discount_01", "Propulsione a vele fotoniche di base", "Sfrutta la pressione di radiazione stellare per lanciare sonde a minor costo.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.DroneCostDiscount, 0.5, 0.5, ICO_DRONE_DISC),
            T("Theory_Drone_cost_discount_02", "Propulsione a vele fotoniche avanzata", "Vele laser focalizzate che riducono drasticamente il costo energetico dei lanci.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.DroneCostDiscount, 2.0, 2.0, ICO_DRONE_DISC),
            T("Theory_Drone_cost_discount_03", "Propulsione a vele fotoniche rivoluzionaria", "Fionde magnetiche orbitali a recupero energetico per spedizioni remote.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.DroneCostDiscount, 9.0, 10.0, ICO_DRONE_DISC),
            T("Theory_Drone_cost_discount_04", "Propulsione a vele fotoniche unificata", "Lancio a punto zero: abbatte il costo di esplorazione verso i settori T5.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.DroneCostDiscount, 39.0, 80.0, ICO_DRONE_DISC),

            // --- OFFLINE PRODUCTION (+75% / +140% / +250% / +400% a Lv.3) ---
            T("Theory_Offline_Production_01", "Cronomeccanica di base", "Mantiene l'efficienza dei collettori energetici durante i periodi offline.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.OfflineProduction, 0.25, 0.25, ICO_OFFLINE),
            T("Theory_Offline_Production_02", "Cronomeccanica avanzata", "Buffer temporali auto-bilancianti per incrementare la resa offline.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.OfflineProduction, 0.60, 0.40, ICO_OFFLINE),
            T("Theory_Offline_Production_03", "Cronomeccanica rivoluzionaria", "Compressione cronale dei cicli passivi ad alto rendimento offline.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.OfflineProduction, 1.20, 0.65, ICO_OFFLINE),
            T("Theory_Offline_Production_04", "Cronomeccanica unificata", "Continuità temporale assoluta per massimizzare i guadagni a gioco chiuso.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.OfflineProduction, 2.00, 1.00, ICO_OFFLINE),

            // --- ASTEROID FREQUENCY (+75% / +140% / +250% / +400% a Lv.3) ---
            T("Theory_Asteroid_Frequency_01", "Meccanica spaziale base", "Traccia e intercetta corpi asteroidali di passaggio vicino all'orbita.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.AsteroidFrequency, 0.25, 0.25, ICO_AST_FREQ),
            T("Theory_Asteroid_Frequency_02", "Meccanica spaziale avanzata", "Attrattori gravitazionali passivi per aumentare il passaggio di asteroidi.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.AsteroidFrequency, 0.60, 0.40, ICO_AST_FREQ),
            T("Theory_Asteroid_Frequency_03", "Meccanica spaziale rivoluzionaria", "Deflessione orbitale selettiva per convogliare sciami asteroidali ricchi.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.AsteroidFrequency, 1.20, 0.65, ICO_AST_FREQ),
            T("Theory_Asteroid_Frequency_04", "Meccanica spaziale unificata", "Risonanza mareale costante per un flusso continuo di asteroidi.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.AsteroidFrequency, 2.00, 1.00, ICO_AST_FREQ),

            // --- ASTEROID IRIDIUM REWARD (+75% / +140% / +250% / +400% a Lv.3) ---
            T("Theory_Asteroid_Reward_01", "Mineralogia dei corpi celesti di base", "Riconosce le vene ad alta concentrazione di Iridio Puro negli asteroidi.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.AsteroidIridiumReward, 0.25, 0.25, ICO_AST_REW),
            T("Theory_Asteroid_Reward_02", "Mineralogia dei corpi celesti avanzata", "Fratturazione laser mirata per recuperare più Iridio da ogni impatto.", TheoryRarity.Avanzata, 100, 5, 15, TheoryBonusType.AsteroidIridiumReward, 0.60, 0.40, ICO_AST_REW),
            T("Theory_Asteroid_Reward_03", "Mineralogia dei corpi celesti rivoluzionaria", "Estrazione magnetica dei frammenti sub-micronici durante l'esplosione.", TheoryRarity.Rivoluzionaria, 100, 8, 40, TheoryBonusType.AsteroidIridiumReward, 1.20, 0.65, ICO_AST_REW),
            T("Theory_Asteroid_Reward_04", "Mineralogia dei corpi celesti unificata", "Trasmutazione risonante dei silicati in Iridio Puro ad ogni impatto.", TheoryRarity.Unificata, 100, 12, 150, TheoryBonusType.AsteroidIridiumReward, 2.00, 1.00, ICO_AST_REW),

            // --- COOLING DISSIPATION (+50% / +100% / +150% a Lv.3) ---
            T("Theory_Cooling_01", "Termodinamica del Vuoto", "Comprensione della dissipazione termica per irraggiamento radiativo nello spazio profondo a 2.7 Kelvin.", TheoryRarity.Base, 100, 3, 5, TheoryBonusType.CoolingDissipationBonus, 0.50, 0.50, ICO_COOLING),
        };
    }

    public static SectorPresetEntry[] GetSectorPresets()
    {
        return new[]
        {
            // TIER 1 (Planet 1-2): 15 Base Theories (5 per sector), Run 1 early Iridium
            S("Sector_U_T1_01", "150",   "400",   25,   2, 2, "2",     4,   6,    5,    5,    30,    2, 3,
                ("Theory_Cooling_01", 25), ("Theory_Asteroid_Frequency_01", 20), ("Theory_Emitter_Growth_01", 20), ("Theory_Probe_Duration_01", 20), ("Theory_Tap_Efficiency_01", 15)),
            S("Sector_U_T1_02", "600",   "1600",  40,   2, 2, "8",     6,   10,   8,    8,    48,    2, 3,
                ("Theory_Drone_cost_discount_01", 25), ("Theory_Offline_Production_01", 20), ("Theory_Probe_Reward_01", 20), ("Theory_Logistic_01", 20), ("Theory_Asteroid_Reward_01", 15)),
            S("Sector_U_T1_03", "2500",  "6000",  60,   3, 3, "25",    10,  14,   12,   12,   72,    2, 3,
                ("Theory_Income_01", 25), ("Theory_Spacecraft_Discount_01", 20), ("Theory_Emitter_Cap_01", 20), ("Theory_Research_cost_discount_01", 20), ("Theory_Scientific_Nodes_01", 15)),

            // TIER 2 (Planet 2-3): 14 Avanzata Theories
            S("Sector_U_T2_01", "2.5e4", "6e4",   90,   3, 2, "300",   18,  28,   15,   20,   120,   2, 4,
                ("Theory_Asteroid_Reward_02", 25), ("Theory_Asteroid_Frequency_02", 20), ("Theory_Emitter_Growth_02", 20), ("Theory_Probe_Duration_02", 20), ("Theory_Tap_Efficiency_02", 15)),
            S("Sector_U_T2_02", "1.4e5", "3.5e5", 135,  3, 3, "1500",  28,  42,   20,   30,   180,   2, 4,
                ("Theory_Logistic_02", 25), ("Theory_Research_cost_discount_02", 20), ("Theory_Probe_Reward_02", 20), ("Theory_Drone_cost_discount_02", 20), ("Theory_Income_02", 15)),
            S("Sector_U_T2_03", "8e5",   "2e6",   180,  3, 3, "8000",  40,  60,   25,   45,   270,   2, 4,
                ("Theory_Offline_Production_02", 25), ("Theory_Spacecraft_Discount_02", 25), ("Theory_Emitter_Cap_02", 25), ("Theory_Scientific_Nodes_02", 25)),

            // TIER 3 (Planet 3-4): 10 Rivoluzionaria Theories
            S("Sector_U_T3_01", "5e10",  "1.5e11",240,  3, 3, "5e8",   80,  130,  40,   80,   480,   3, 4,
                ("Theory_Drone_cost_discount_03", 30), ("Theory_Spacecraft_Discount_03", 30), ("Theory_Probe_Duration_03", 20), ("Theory_Tap_Efficiency_03", 20)),
            S("Sector_U_T3_02", "5e11",  "1.5e12",360,  4, 3, "5e9",   130, 210,  60,   120,  720,   3, 4,
                ("Theory_Income_03", 35), ("Theory_Logistic_03", 35), ("Theory_Emitter_Growth_03", 30)),
            S("Sector_U_T3_03", "5e12",  "1.5e13",480,  4, 4, "5e10",  200, 320,  80,   180,  1080,  3, 4,
                ("Theory_Asteroid_Reward_03", 35), ("Theory_Probe_Reward_03", 35), ("Theory_Emitter_Cap_03", 30)),

            // TIER 4 (Planet 4-6): 4 Rivoluzionaria + 6 Unificata Theories
            S("Sector_U_T4_01", "5e17",  "1.5e18",600,  4, 4, "5e15",  380, 600,  120,  320,  1920,  3, 5,
                ("Theory_Offline_Production_03", 35), ("Theory_Asteroid_Frequency_03", 35), ("Theory_Scientific_Nodes_03", 30)),
            S("Sector_U_T4_02", "5e18",  "1.5e19",840,  4, 4, "5e16",  550, 900,  160,  480,  2880,  3, 5,
                ("Theory_Research_cost_discount_03", 30), ("Theory_Drone_cost_discount_04", 25), ("Theory_Probe_Duration_04", 25), ("Theory_Tap_Efficiency_04", 20)),
            S("Sector_U_T4_03", "5e19",  "1.5e20",1080, 4, 5, "5e17",  800, 1300, 220,  700,  4200,  3, 5,
                ("Theory_Asteroid_Reward_04", 35), ("Theory_Probe_Reward_04", 35), ("Theory_Emitter_Growth_04", 30)),

            // TIER 5 (Planet 5-6 & Post-Reset): 8 Unificata Theories
            S("Sector_U_T5_01", "5e25",  "1.5e26",1200, 4, 4, "5e23",  1800, 2800, 400,  1800, 10800, 4, 6,
                ("Theory_Asteroid_Frequency_04", 35), ("Theory_Offline_Production_04", 35), ("Theory_Scientific_Nodes_04", 30)),
            S("Sector_U_T5_02", "5e29",  "1.5e30",1500, 4, 5, "5e27",  3200, 4800, 650,  3200, 19200, 4, 6,
                ("Theory_Spacecraft_Discount_04", 35), ("Theory_Research_cost_discount_04", 35), ("Theory_Emitter_Cap_04", 30)),
            S("Sector_U_T5_03", "5e33",  "1.5e34",1800, 5, 6, "5e31",  6000, 9000, 1000, 6000, 36000, 4, 6,
                ("Theory_Income_04", 50), ("Theory_Logistic_04", 50)),
        };
    }

    private static ResearchPresetEntry R(
        string id, string title, string description, int tier,
        ResearchType type, ResearchTarget target, double bonusValue, bool isExp,
        double baseMantissa, long baseExponent, float costFactor, int maxLevel)
    {
        return new ResearchPresetEntry
        {
            id = id,
            title = title,
            description = description,
            tier = tier,
            type = type,
            target = target,
            bonusValue = bonusValue,
            isExponentialBonus = isExp,
            baseCostMantissa = baseMantissa,
            baseCostExponent = baseExponent,
            costFactor = costFactor,
            maxLevel = maxLevel
        };
    }

    private static TheoryPresetEntry T(
        string id, string theoryName, string discoveryLog, TheoryRarity rarity,
        int dropWeight, int baseDataRequired, int baseIridiumCost,
        TheoryBonusType bonusType, double baseBonusValue, double bonusPerLevel, string iconAssetPath)
    {
        return new TheoryPresetEntry
        {
            id = id,
            theoryName = theoryName,
            discoveryLog = discoveryLog,
            rarity = rarity,
            dropWeight = dropWeight,
            baseDataRequired = baseDataRequired,
            baseIridiumCost = baseIridiumCost,
            bonusType = bonusType,
            baseBonusValue = baseBonusValue,
            bonusPerLevel = bonusPerLevel,
            iconAssetPath = iconAssetPath
        };
    }

    private static SectorPresetEntry S(
        string id, string scanCost, string colCost, int durationSeconds,
        int reqScans, int reqColProbes, string localEnergyPerSec,
        int minIriScan, int maxIriScan, int colIriCost, int shipIriAmt, int passiveIriHour,
        int minData, int maxData, params (string theoryId, int weight)[] theoryPool)
    {
        return new SectorPresetEntry
        {
            id = id,
            fixedEnergyCost = scanCost,
            colonizationEnergyCost = colCost,
            durationSeconds = durationSeconds,
            requiredScans = reqScans,
            requiredColonizationProbes = reqColProbes,
            localEnergyPerSec = localEnergyPerSec,
            minIridiumPerScan = minIriScan,
            maxIridiumPerScan = maxIriScan,
            colonizationIridiumCost = colIriCost,
            colonyShipmentIridiumAmount = shipIriAmt,
            passiveIridiumPerHour = passiveIriHour,
            minDataDrops = minData,
            maxDataDrops = maxData,
            theoryPool = theoryPool ?? Array.Empty<(string, int)>()
        };
    }

    [MenuItem("Tools/Space Inc/Apply Master Balance Preset")]
    public static void ApplyPresetMenu()
    {
        ApplyPreset(true);
    }

    public static void ApplyPresetBatch()
    {
        ApplyPreset(true);
        Debug.Log("[MasterBalanceApplierTool] Batch balance preset completed successfully.");
    }

    public static void ApplyPreset(bool saveAssets = true)
    {
        // 1. Delete deprecated *_off ResearchDefinition assets
        int deletedCount = 0;
        foreach (string deprecatedPath in DeprecatedOfflineResearchPaths)
        {
            if (File.Exists(deprecatedPath))
            {
                if (AssetDatabase.DeleteAsset(deprecatedPath))
                {
                    deletedCount++;
                }
            }
        }

        AssetDatabase.Refresh();

        // 2. Upsert all 55 calibrated ResearchDefinition assets
        var researchPresets = GetResearchPresets();
        var syncedResearchAssets = new List<ResearchDefinition>(researchPresets.Length);

        foreach (var entry in researchPresets)
        {
            string assetPath = $"{ResearchDataFolder}/{entry.id}.asset";
            ResearchDefinition def = AssetDatabase.LoadAssetAtPath<ResearchDefinition>(assetPath);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<ResearchDefinition>();
                AssetDatabase.CreateAsset(def, assetPath);
            }

            def.id = entry.id;
            def.title = entry.title;
            def.description = entry.description;
            def.costType = CurrencyType.Energy;
            def.tier = entry.tier;
            def.type = entry.type;
            def.target = entry.target;
            def.bonusValue = entry.bonusValue;
            def.isExponentialBonus = entry.isExponentialBonus;
            def.costCurve = CostCurve.Exponential;
            def.baseCost = entry.GetBaseCost();
            def.costFactor = entry.costFactor;
            def.maxLevel = entry.maxLevel;
            if (def.manualCosts == null) def.manualCosts = new List<BigDouble>();
            else def.manualCosts.Clear();

            string iconPath = $"{ResearchIconsFolder}/{entry.id}.png";
            if (!File.Exists(iconPath))
            {
                iconPath = ResearchIconLinker.GetFallbackIconPath(ResearchIconsFolder, entry.target);
            }
            EnsureSpriteImport(iconPath);
            Sprite iconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
            if (iconSprite != null)
            {
                def.icon = iconSprite;
            }
            else
            {
                Debug.LogWarning($"[MasterBalanceApplierTool] Icona non trovata per '{entry.id}' in '{iconPath}'.");
            }

            EditorUtility.SetDirty(def);
            syncedResearchAssets.Add(def);
        }

        // 3. Upsert all calibrated PhysicalTheorySO assets
        var theoryPresets = GetTheoryPresets();
        var theoryLookup = new Dictionary<string, PhysicalTheorySO>(theoryPresets.Length);
        var syncedTheories = new List<PhysicalTheorySO>(theoryPresets.Length);
        foreach (var tEntry in theoryPresets)
        {
            string tPath = $"{TheoriesDataFolder}/{tEntry.id}.asset";
            PhysicalTheorySO theory = AssetDatabase.LoadAssetAtPath<PhysicalTheorySO>(tPath);
            if (theory == null)
            {
                theory = ScriptableObject.CreateInstance<PhysicalTheorySO>();
                AssetDatabase.CreateAsset(theory, tPath);
            }

            theory.id = tEntry.id;
            theory.theoryName = tEntry.theoryName;
            theory.discoveryLog = tEntry.discoveryLog;
            theory.rarity = tEntry.rarity;
            theory.dropWeight = tEntry.dropWeight;
            theory.baseDataRequired = tEntry.baseDataRequired;
            theory.baseIridiumCost = tEntry.baseIridiumCost;
            theory.bonusType = tEntry.bonusType;
            theory.baseBonusValue = tEntry.baseBonusValue;
            theory.bonusPerLevel = tEntry.bonusPerLevel;

            if (!string.IsNullOrEmpty(tEntry.iconAssetPath))
            {
                EnsureSpriteImport(tEntry.iconAssetPath);
                Sprite tSprite = AssetDatabase.LoadAssetAtPath<Sprite>(tEntry.iconAssetPath);
                if (tSprite != null) theory.icon = tSprite;
            }

            EditorUtility.SetDirty(theory);
            theoryLookup[theory.id] = theory;
            syncedTheories.Add(theory);
        }

        // 4. Update all 15 Universal Sectors
        var sectorPresets = GetSectorPresets();
        var syncedSectors = new List<SectorTargetSO>(sectorPresets.Length);
        int updatedSectors = 0;
        foreach (var sEntry in sectorPresets)
        {
            string sectorPath = $"{UniversalSectorsFolder}/{sEntry.id}.asset";
            SectorTargetSO sector = AssetDatabase.LoadAssetAtPath<SectorTargetSO>(sectorPath);
            if (sector == null)
            {
                Debug.LogError($"[MasterBalanceApplierTool] Settore mancante: {sectorPath}");
                continue;
            }

            sector.fixedEnergyCost = sEntry.fixedEnergyCost;
            sector.colonizationEnergyCost = sEntry.colonizationEnergyCost;
            sector.durationSeconds = sEntry.durationSeconds;
            sector.requiredScans = sEntry.requiredScans;
            sector.requiredColonizationProbes = sEntry.requiredColonizationProbes;
            sector.localEnergyPerSec = sEntry.localEnergyPerSec;
            sector.minIridiumPerScan = sEntry.minIridiumPerScan;
            sector.maxIridiumPerScan = sEntry.maxIridiumPerScan;
            sector.colonizationIridiumCost = sEntry.colonizationIridiumCost;
            sector.colonyShipmentIntervalMinutes = 10f;
            sector.colonyShipmentIridiumAmount = sEntry.colonyShipmentIridiumAmount;
            sector.passiveIridiumPerHour = sEntry.passiveIridiumPerHour;
            sector.minDataDrops = sEntry.minDataDrops;
            sector.maxDataDrops = sEntry.maxDataDrops;

            if (sEntry.theoryPool != null && sEntry.theoryPool.Length > 0)
            {
                if (sector.theoryPool == null) sector.theoryPool = new List<SectorTargetSO.SectorTheoryPoolItem>();
                else sector.theoryPool.Clear();

                foreach (var tp in sEntry.theoryPool)
                {
                    if (theoryLookup.TryGetValue(tp.theoryId, out PhysicalTheorySO th) && th != null)
                    {
                        sector.theoryPool.Add(new SectorTargetSO.SectorTheoryPoolItem
                        {
                            theory = th,
                            dropWeight = tp.weight
                        });
                    }
                }
            }

            EditorUtility.SetDirty(sector);
            syncedSectors.Add(sector);
            updatedSectors++;
        }

        if (saveAssets)
        {
            AssetDatabase.SaveAssets();
        }

        // 5. Link all icons (also updates research_linker_result.txt and Core_Systems.prefab researchDatabase)
        ResearchIconLinker.LinkAllIcons();

        // 6. Safely sync Core_Systems.prefab data-only fields without modifying any UI hierarchy / RectTransforms
        SyncCoreSystemsPrefab(syncedResearchAssets, syncedTheories, syncedSectors);

        if (saveAssets)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        Debug.Log($"[MasterBalanceApplierTool] Applicazione completata! Rimossi {deletedCount} asset *_off, aggiornate {syncedResearchAssets.Count} ricerche, {syncedTheories.Count} teorie, {updatedSectors} settori universali e Core_Systems.prefab.");
    }

    private static void EnsureSpriteImport(string iconPath)
    {
        if (!File.Exists(iconPath)) return;
        TextureImporter importer = AssetImporter.GetAtPath(iconPath) as TextureImporter;
        if (importer == null) return;

        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            changed = true;
        }
        if (importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.spriteImportMode = SpriteImportMode.Single;
            changed = true;
        }
        if (changed)
        {
            importer.SaveAndReimport();
        }
    }

    private static void SyncCoreSystemsPrefab(List<ResearchDefinition> researches, List<PhysicalTheorySO> theories = null, List<SectorTargetSO> sectors = null)
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(CoreSystemsPrefabPath);
        if (prefabRoot == null)
        {
            Debug.LogError($"[MasterBalanceApplierTool] Impossibile aprire prefab: {CoreSystemsPrefabPath}");
            return;
        }

        try
        {
            GameManager gm = prefabRoot.GetComponentInChildren<GameManager>(true);
            if (gm != null)
            {
                gm.initialLogisticsCap = new BigDouble(4, 0);
                gm.BaseAutoGrowthSpeed = 0.5;
                gm.mainLoopTimeExpectedHours = GameManager.BASELINE_MAIN_LOOP_HOURS;
                gm.offlineProductionRatio = 0.5;
                gm.baseMaxOfflineSeconds = 7200;
                EditorUtility.SetDirty(gm);
            }

            ResearchManager rm = prefabRoot.GetComponentInChildren<ResearchManager>(true);
            if (rm != null)
            {
                rm.researchDatabase = researches
                    .Where(r => r != null)
                    .OrderBy(r => r.tier)
                    .ThenBy(r => r.name, StringComparer.Ordinal)
                    .ToList();
                rm.tierRequirements = ResearchManager.GetDefaultTierRequirements();
                EditorUtility.SetDirty(rm);
            }

            DroneManager dm = prefabRoot.GetComponentInChildren<DroneManager>(true);
            if (dm != null)
            {
                if (theories != null && theories.Count > 0)
                {
                    dm.allTheories = theories.Where(t => t != null).OrderBy(t => t.id, StringComparer.Ordinal).ToList();
                }
                if (sectors != null && sectors.Count > 0)
                {
                    dm.allSectors = sectors.Where(s => s != null).OrderBy(s => s.tierDistanceLevel).ThenBy(s => s.id, StringComparer.Ordinal).ToList();
                }
                EditorUtility.SetDirty(dm);
            }

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, CoreSystemsPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }
}
