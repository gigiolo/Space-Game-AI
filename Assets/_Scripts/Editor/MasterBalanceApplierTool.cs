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
    }

    private const string ResearchDataFolder = "Assets/Resources/ResearchData";
    private const string ResearchIconsFolder = "Assets/Resources/Icons/Research_Icons";
    private const string UniversalSectorsFolder = "Assets/Resources/Sectors/Universal";
    private const string CoreSystemsPrefabPath = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";

    private static readonly string[] DeprecatedOfflineResearchPaths = new[]
    {
        "Assets/Resources/ResearchData/11_res_t3_off.asset",
        "Assets/Resources/ResearchData/23_res_t6_off.asset",
        "Assets/Resources/ResearchData/31_res_t8_off.asset",
        "Assets/Resources/ResearchData/43_res_t11_off.asset",
        "Assets/Resources/ResearchData/55_res_t14_off.asset",
    };

    public static ResearchPresetEntry[] GetResearchPresets()
    {
        return new[]
        {
            // --- TIER 1 ---
            R("01_res_t1_prod",  "Efficienza Nanobot",          "Aumenta la produzione di energia del +25% per livello.", 1, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 0.25, false, 1.8, -1, 1.30f, 32),
            R("02_res_t1_cap",   "Protocolli di Espansione",    "Aumenta il limite massimo di Emitter di +2 per livello.", 1, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 2.0, false, 4.0, -1, 1.29f, 30),
            R("03_res_t1_click", "Sovraccarico Manuale",        "Potenzia il moltiplicatore dell'Energy Button (+0.10x per livello).", 1, ResearchType.Additive, ResearchTarget.ClickPower, 0.10, false, 4.0, 0, 1.70f, 8),
            R("03b_res_t1_cool", "Dissipatori Passivi",         "Potenzia la dissipazione termica di base (+0.0005/s per livello).", 1, ResearchType.Additive, ResearchTarget.CoolingCapacity, 0.0005, false, 6.0, 0, 1.50f, 10),

            // --- TIER 2 ---
            R("04_res_t2_cap",   "Cupole Geodetiche",           "Aumenta il limite massimo di Emitter di +5 per livello.", 2, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 5.0, false, 2.5, 2, 1.22f, 25),
            R("05_res_t2_prod",  "Processori Quantici",         "Aumenta la produzione di energia del +50% per livello.", 2, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 0.50, false, 2.8, 2, 1.16f, 32),
            R("06_res_t2_log",   "Iper-Condotti",               "Aumenta la capacità logistica del +200% per livello.", 2, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 2.00, false, 2.0, 2, 1.19f, 27),
            R("07_res_t2_speed", "Sciame Replicante",           "Accelera la generazione passiva di nuovi Emitter (+0.020/s per livello).", 2, ResearchType.Additive, ResearchTarget.EmitterProductionSpeed, 0.02, false, 2.5, 2, 1.65f, 10),

            // --- TIER 3 ---
            R("08_res_t3_cap",   "Anelli Orbitali",             "Aumenta il limite massimo di Emitter di +10 per livello.", 3, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 10.0, false, 2.5, 4, 1.26f, 25),
            R("09_res_t3_prod",  "Reattori a Materia Oscura",   "Aumenta la produzione globale del +75% per livello.", 3, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 0.75, false, 3.0, 4, 1.20f, 32),
            R("10_res_t3_log",   "Logistica a Wormhole",        "Aumenta la capacità logistica del +200% per livello.", 3, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 2.00, false, 2.0, 4, 1.20f, 31),
            R("11_res_t3_cool",  "Radiatori a Elio Liquido",    "Potenzia la dissipazione termica criogenica (+0.0010/s per livello).", 3, ResearchType.Additive, ResearchTarget.CoolingCapacity, 0.0010, false, 2.5, 4, 1.80f, 10),

            // --- TIER 4 ---
            R("12_res_t4_prod",  "Sintesi Antimateria",         "Aumenta la produzione globale del +150% per livello.", 4, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 1.50, false, 6.0, 6, 1.21f, 30),
            R("13_res_t4_cap",   "Ingegneria Planetaria",       "Aumenta il limite di Emitter di +15 per livello.", 4, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 15.0, false, 8.0, 6, 1.38f, 15),
            R("14_res_t4_log",   "Logistica a Singolarità",     "Aumenta la capacità logistica del +250% per livello.", 4, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 2.50, false, 5.0, 6, 1.22f, 28),
            R("15_res_t4_click", "Sovraccarico Neurale",        "Potenzia il moltiplicatore dell'Energy Button (+0.10x per livello).", 4, ResearchType.Additive, ResearchTarget.ClickPower, 0.10, false, 1.0, 7, 1.75f, 10),

            // --- TIER 5 (Milestone) ---
            R("16_res_t5_prod",  "Estrazione a Punti Zero",     "Moltiplica ESPONENZIALMENTE la produzione (x2 per livello).", 5, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 2.00, true, 1.5, 9, 2.80f, 5),
            R("17_res_t5_cap",   "Megastrutture",               "Aumenta il limite di Emitter di +25 per livello.", 5, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 25.0, false, 2.0, 9, 1.65f, 12),
            R("18_res_t5_log",   "Condotti Entangled",          "Moltiplica ESPONENZIALMENTE la logistica (x2 per livello).", 5, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 2.00, true, 1.0, 9, 2.35f, 6),
            R("19_res_t5_speed", "Matrici Auto-Replicanti",     "Accelera la generazione passiva di Emitter (+0.015/s per livello).", 5, ResearchType.Additive, ResearchTarget.EmitterProductionSpeed, 0.015, false, 1.2, 9, 1.85f, 10),

            // --- TIER 6 ---
            R("20_res_t6_prod",  "Dyson Swarm",                 "Aumenta la produzione globale del +350% per livello.", 6, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 3.50, false, 3.9, 11, 1.175f, 36),
            R("21_res_t6_cap",   "Colonizzazione Crostale",     "Aumenta il limite di Emitter di +50 per livello.", 6, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 50.0, false, 6.0, 11, 1.65f, 10),
            R("22_res_t6_log",   "Fasce di Trasporto",          "Aumenta la capacità logistica del +500% per livello.", 6, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 5.00, false, 3.0, 11, 1.18f, 35),
            R("23_res_t6_cool",  "Scambiatori Criogenici",      "Dissipazione criogenica ad alta portata (+0.0015/s per livello).", 6, ResearchType.Additive, ResearchTarget.CoolingCapacity, 0.0015, false, 4.8, 11, 1.68f, 10),

            // --- TIER 7 ---
            R("24_res_t7_prod",  "Reattori a Stringhe Cosmiche","Aumenta la produzione globale del +600% per livello.", 7, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 6.00, false, 5.28, 13, 1.17f, 37),
            R("25_res_t7_cap",   "Ingegneria Galattica",        "Aumenta il limite di Emitter di +75 per livello.", 7, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 75.0, false, 7.92, 13, 1.38f, 18),
            R("26_res_t7_log",   "Ponti di Einstein-Rosen",     "Aumenta la capacità logistica del +1200% per livello.", 7, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 12.00, false, 4.40, 13, 1.175f, 36),
            R("27_res_t7_speed", "Forgia di Materia Oscura",    "Accelera la generazione passiva di Emitter (+0.015/s per livello).", 7, ResearchType.Additive, ResearchTarget.EmitterProductionSpeed, 0.015, false, 6.16, 13, 1.85f, 10),

            // --- TIER 8 ---
            R("28_res_t8_prod",  "Estrai-Buchi Neri",           "Aumenta la produzione globale del +400% per livello.", 8, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 4.00, false, 5.04, 16, 1.195f, 38),
            R("29_res_t8_cap",   "Colonizzazione di Ammassi",   "Aumenta il limite di Emitter di +100 per livello.", 8, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 100.0, false, 7.56, 16, 1.90f, 11),
            R("30_res_t8_log",   "Logistica Interdimensionale", "Aumenta la capacità logistica del +600% per livello.", 8, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 6.00, false, 3.60, 16, 1.20f, 37),
            R("31_res_t8_cool",  "Condensatori Sub-Zero",       "Estrae calore in eccesso tramite condensazione quantistica (+0.0025/s per livello).", 8, ResearchType.Additive, ResearchTarget.CoolingCapacity, 0.0025, false, 6.48, 16, 1.85f, 10),

            // --- TIER 9 ---
            R("32_res_t9_prod",  "Raccolto a Falso Vuoto",      "Aumenta la produzione globale del +1000% per livello.", 9, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 10.00, false, 3.50, 20, 1.22f, 39),
            R("33_res_t9_cap",   "Imperio Universale",          "Aumenta il limite di Emitter di +100 per livello.", 9, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 100.0, false, 5.00, 20, 1.75f, 13),
            R("34_res_t9_log",   "Warp Multi-Versale",          "Aumenta la capacità logistica del +1000% per livello.", 9, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 10.00, false, 2.50, 20, 1.168f, 54),
            R("35_res_t9_click", "Piegatura del Tessuto Spaziale", "Potenzia il moltiplicatore dell'Energy Button (+0.10x per livello).", 9, ResearchType.Additive, ResearchTarget.ClickPower, 0.10, false, 6.25, 20, 1.72f, 12),

            // --- TIER 10 (Milestone) ---
            R("36_res_t10_prod", "Generatore di Entropia",      "Moltiplica ESPONENZIALMENTE la produzione (x3 per livello).", 10, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 3.00, true, 3.50, 23, 2.40f, 6),
            R("37_res_t10_cap",  "Punto Omega",                 "Aumenta il limite di Emitter di +125 per livello.", 10, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 125.0, false, 5.00, 23, 1.80f, 10),
            R("38_res_t10_log",  "Rete Logistica Divina",       "Moltiplica ESPONENZIALMENTE la logistica (x4 per livello).", 10, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 4.00, true, 2.50, 23, 2.70f, 5),
            R("39_res_t10_speed","Creazione Ex Nihilo",         "Accelera la generazione passiva di Emitter (+0.015/s per livello).", 10, ResearchType.Additive, ResearchTarget.EmitterProductionSpeed, 0.015, false, 3.00, 23, 1.85f, 10),

            // --- TIER 11 ---
            R("40_res_t11_prod", "Sintesi di Universi Paralleli","Aumenta la produzione globale del +20000% per livello.", 11, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 200.0, false, 1.125, 26, 1.15f, 47),
            R("41_res_t11_cap",  "Dominio del Multiverso",      "Aumenta il limite di Emitter di +150 per livello.", 11, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 150.0, false, 1.65, 26, 1.85f, 10),
            R("42_res_t11_log",  "Condotti a N-Dimensioni",     "Aumenta la capacità logistica del +25000% per livello.", 11, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 250.0, false, 7.50, 25, 1.168f, 43),
            R("43_res_t11_cool", "Pozzi Termici Quantistici",   "Dissipazione termodinamica avanzata nel vuoto (+0.0050/s per livello).", 11, ResearchType.Additive, ResearchTarget.CoolingCapacity, 0.0050, false, 1.35, 26, 1.90f, 10),

            // --- TIER 12 ---
            R("44_res_t12_prod", "Assimilazione della Realtà",  "Aumenta la produzione globale del +500% per livello.", 12, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 5.00, false, 3.30, 29, 1.18f, 40),
            R("45_res_t12_cap",  "Espansione Oltre-Mondo",      "Aumenta il limite di Emitter di +200 per livello.", 12, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 200.0, false, 4.84, 29, 2.15f, 8),
            R("46_res_t12_log",  "Flusso Onnipresente",         "Aumenta la capacità logistica del +500% per livello.", 12, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 5.00, false, 2.20, 29, 1.19f, 38),
            R("47_res_t12_click","Intervento del Creatore",     "Potenzia il moltiplicatore dell'Energy Button (+0.15x per livello).", 12, ResearchType.Additive, ResearchTarget.ClickPower, 0.15, false, 6.16, 29, 1.85f, 10),

            // --- TIER 13 ---
            R("48_res_t13_prod", "Ascensione Energetica",       "Aumenta la produzione globale del +800% per livello.", 13, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 8.00, false, 1.65, 32, 1.205f, 39),
            R("49_res_t13_cap",  "Densità Infinita",            "Aumenta il limite di Emitter di +200 per livello.", 13, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 200.0, false, 2.20, 32, 1.98f, 9),
            R("50_res_t13_log",  "Onniveggenza Logistica",      "Aumenta la capacità logistica del +700% per livello.", 13, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 7.00, false, 1.10, 32, 1.20f, 40),
            R("51_res_t13_speed","Evoluzione Spontanea",        "Accelera la generazione passiva di Emitter (+0.010/s per livello).", 13, ResearchType.Additive, ResearchTarget.EmitterProductionSpeed, 0.010, false, 1.98, 32, 2.45f, 7),

            // --- TIER 14 (Milestone) ---
            R("52_res_t14_prod", "Il Fine Ultimo",              "Moltiplica ESPONENZIALMENTE la produzione (x2.5 per livello).", 14, ResearchType.Multiplier, ResearchTarget.GlobalProduction, 2.50, true, 6.15, 36, 3.20f, 5),
            R("53_res_t14_cap",  "Orizzonte degli Eventi",      "Aumenta il limite di Emitter di +250 per livello.", 14, ResearchType.Additive, ResearchTarget.EmitterMaxCap, 250.0, false, 8.20, 36, 3.20f, 5),
            R("54_res_t14_log",  "Singolarità Perfetta",        "Moltiplica ESPONENZIALMENTE la logistica (x2.5 per livello).", 14, ResearchType.Multiplier, ResearchTarget.LogisticsCapacity, 2.50, true, 4.10, 36, 3.20f, 5),
        };
    }

    public static SectorPresetEntry[] GetSectorPresets()
    {
        return new[]
        {
            // TIER 1 (Planet 1)
            S("Sector_U_T1_01", "150",   "400",   25,   2, 2, "2"),
            S("Sector_U_T1_02", "600",   "1600",  40,   2, 2, "8"),
            S("Sector_U_T1_03", "2500",  "6000",  60,   3, 3, "25"),

            // TIER 2 (Planet 2)
            S("Sector_U_T2_01", "2.5e4", "6e4",   90,   3, 2, "300"),
            S("Sector_U_T2_02", "1.4e5", "3.5e5", 135,  3, 3, "1500"),
            S("Sector_U_T2_03", "8e5",   "2e6",   180,  3, 3, "8000"),

            // TIER 3 (Planet 3)
            S("Sector_U_T3_01", "5e10",  "1.5e11",240,  3, 3, "5e8"),
            S("Sector_U_T3_02", "5e11",  "1.5e12",360,  4, 3, "5e9"),
            S("Sector_U_T3_03", "5e12",  "1.5e13",480,  4, 4, "5e10"),

            // TIER 4 (Planet 4)
            S("Sector_U_T4_01", "5e17",  "1.5e18",600,  4, 4, "5e15"),
            S("Sector_U_T4_02", "5e18",  "1.5e19",840,  4, 4, "5e16"),
            S("Sector_U_T4_03", "5e19",  "1.5e20",1080, 4, 5, "5e17"),

            // TIER 5 (Planet 5 - Planet 6)
            S("Sector_U_T5_01", "5e25",  "1.5e26",1200, 4, 4, "5e23"),
            S("Sector_U_T5_02", "5e29",  "1.5e30",1500, 4, 5, "5e27"),
            S("Sector_U_T5_03", "5e33",  "1.5e34",1800, 5, 6, "5e31"),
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

    private static SectorPresetEntry S(
        string id, string scanCost, string colCost, int durationSeconds,
        int reqScans, int reqColProbes, string localEnergyPerSec)
    {
        return new SectorPresetEntry
        {
            id = id,
            fixedEnergyCost = scanCost,
            colonizationEnergyCost = colCost,
            durationSeconds = durationSeconds,
            requiredScans = reqScans,
            requiredColonizationProbes = reqColProbes,
            localEnergyPerSec = localEnergyPerSec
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

        // 3. Update all 15 Universal Sectors
        var sectorPresets = GetSectorPresets();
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

            EditorUtility.SetDirty(sector);
            updatedSectors++;
        }

        if (saveAssets)
        {
            AssetDatabase.SaveAssets();
        }

        // 4. Link all icons (also updates research_linker_result.txt and Core_Systems.prefab researchDatabase)
        ResearchIconLinker.LinkAllIcons();

        // 5. Safely sync Core_Systems.prefab data-only fields without modifying any UI hierarchy / RectTransforms
        SyncCoreSystemsPrefab(syncedResearchAssets);

        if (saveAssets)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        Debug.Log($"[MasterBalanceApplierTool] Applicazione completata! Rimossi {deletedCount} asset *_off, aggiornate {syncedResearchAssets.Count} ricerche, {updatedSectors} settori universali e Core_Systems.prefab.");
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

    private static void SyncCoreSystemsPrefab(List<ResearchDefinition> researches)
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

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, CoreSystemsPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }
}
