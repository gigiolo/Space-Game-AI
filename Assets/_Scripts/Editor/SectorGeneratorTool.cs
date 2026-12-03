#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class SectorGeneratorTool
{
    private const string BASE_SECTORS_PATH = "Assets/Resources/Sectors";
    private const string UNIVERSAL_SECTORS_PATH = "Assets/Resources/Sectors/Universal";

    public struct TheoryDropSetup
    {
        public string theoryPath;
        public int dropWeight;

        public TheoryDropSetup(string path, int weight)
        {
            theoryPath = path;
            dropWeight = weight;
        }
    }

    public struct SectorDataSetup
    {
        public string id;
        public string targetName;
        public string description;
        public string iconPath;
        public SectorCelestialType celestialType;
        public SectorTargetSO.OrbitKinematicType kinematicType;
        public bool hasEllipticalOrbit;
        public bool enableSelfRotation;
        public float selfRotationSpeed;
        public int tierDistanceLevel;
        public float distanceLightYears;
        public float orbitAngleDegrees;
        public string fixedEnergyCost;
        public int durationSeconds;
        public int requiredScans;
        public int minDataDrops;
        public int maxDataDrops;
        public TheoryDropSetup[] theories;
        public int minIridiumPerScan;
        public int maxIridiumPerScan;
        public int passiveIridiumPerHour;
        public string storyChapterPath;
        public int requiredColonizationProbes;
        public string colonizationEnergyCost;
        public int colonizationIridiumCost;
        public string localEnergyPerSec;
        public float colonyShipmentIntervalMinutes;
        public int colonyShipmentIridiumAmount;
        public bool opensWormholeOnDysonCompletion;
        public float timeDilationSimulatedHours;
    }

    private static readonly SectorDataSetup[] UniversalSectors = new SectorDataSetup[]
    {
        // =====================================================================
        // TIER 1: SPAZIO LOCALE (0.01 - 0.10 AL)
        // =====================================================================
        new SectorDataSetup
        {
            id = "Sector_U_T1_01",
            targetName = "Cintura di Detriti Interna",
            description = "Fascia densa di micrometeoriti e polveri ferrose in orbita ravvicinata. Ideale per collaudare i sensori delle prime sonde.",
            iconPath = "Assets/Resources/Icons/geology.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.Auto,
            hasEllipticalOrbit = true,
            enableSelfRotation = false,
            selfRotationSpeed = 0f,
            tierDistanceLevel = 1,
            distanceLightYears = 0.03f,
            orbitAngleDegrees = 45f,
            fixedEnergyCost = "500",
            durationSeconds = 30,
            requiredScans = 2,
            minDataDrops = 1,
            maxDataDrops = 2,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Cooling_01.asset", 60),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Frequency_01.asset", 40)
            },
            minIridiumPerScan = 2,
            maxIridiumPerScan = 4,
            passiveIridiumPerHour = 6,
            requiredColonizationProbes = 2,
            colonizationEnergyCost = "1500",
            colonizationIridiumCost = 5,
            localEnergyPerSec = "15",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 3
        },
        new SectorDataSetup
        {
            id = "Sector_U_T1_02",
            targetName = "Anomalia Magnetica Beta",
            description = "Vortice di correnti ioniche che deflette le comunicazioni radio. Nasconde un giacimento metallico ad alta purezza.",
            iconPath = "Assets/Resources/Icons/atomic.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.Auto,
            hasEllipticalOrbit = true,
            enableSelfRotation = false,
            selfRotationSpeed = 0f,
            tierDistanceLevel = 1,
            distanceLightYears = 0.06f,
            orbitAngleDegrees = 165f,
            fixedEnergyCost = "1500",
            durationSeconds = 45,
            requiredScans = 3,
            minDataDrops = 1,
            maxDataDrops = 2,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Drone_cost_discount_01.asset", 60),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Offline_Production_01.asset", 40)
            },
            minIridiumPerScan = 3,
            maxIridiumPerScan = 6,
            passiveIridiumPerHour = 9,
            requiredColonizationProbes = 2,
            colonizationEnergyCost = "4500",
            colonizationIridiumCost = 6,
            localEnergyPerSec = "25",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 4
        },
        new SectorDataSetup
        {
            id = "Sector_U_T1_03",
            targetName = "Pozzo Gravitazionale Primario",
            description = "Zona di equilibrio orbitale di Lagrange L1 dove si accumulano frammenti ad alto contenuto di Iridio primordiale.",
            iconPath = "Assets/Resources/Icons/gravity.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.Auto,
            hasEllipticalOrbit = true,
            enableSelfRotation = false,
            selfRotationSpeed = 0f,
            tierDistanceLevel = 1,
            distanceLightYears = 0.09f,
            orbitAngleDegrees = 285f,
            fixedEnergyCost = "3500",
            durationSeconds = 60,
            requiredScans = 3,
            minDataDrops = 1,
            maxDataDrops = 2,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Income_01.asset", 60),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Spacecraft_Discount_01.asset", 40)
            },
            minIridiumPerScan = 4,
            maxIridiumPerScan = 8,
            passiveIridiumPerHour = 12,
            storyChapterPath = "Assets/Resources/Story_chapters/StoryChapter_1.asset",
            requiredColonizationProbes = 3,
            colonizationEnergyCost = "10000",
            colonizationIridiumCost = 8,
            localEnergyPerSec = "40",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 5
        },

        // =====================================================================
        // TIER 2: SISTEMA INTERNO (0.10 - 0.50 AL)
        // =====================================================================
        new SectorDataSetup
        {
            id = "Sector_U_T2_01",
            targetName = "Campi di Polvere Ionizzata",
            description = "Vasta distesa di plasma rarefatto generata dal vento stellare. La densità dei flussi richiede scansioni reiterate.",
            iconPath = "Assets/Resources/Icons/atomic.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.Auto,
            hasEllipticalOrbit = true,
            enableSelfRotation = false,
            selfRotationSpeed = 0f,
            tierDistanceLevel = 2,
            distanceLightYears = 0.16f,
            orbitAngleDegrees = 30f,
            fixedEnergyCost = "50000",
            durationSeconds = 90,
            requiredScans = 3,
            minDataDrops = 1,
            maxDataDrops = 2,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Reward_01.asset", 60),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Frequency_02.asset", 40)
            },
            minIridiumPerScan = 8,
            maxIridiumPerScan = 14,
            passiveIridiumPerHour = 18,
            requiredColonizationProbes = 3,
            colonizationEnergyCost = "150000",
            colonizationIridiumCost = 10,
            localEnergyPerSec = "120",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 7
        },
        new SectorDataSetup
        {
            id = "Sector_U_T2_02",
            targetName = "Fronte di Radiazione Solare",
            description = "Sperone stellare che emette fasci gamma periodici. La mappatura completa stabilizza la rotta per i convogli.",
            iconPath = "Assets/Resources/Icons/satellite.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.Auto,
            hasEllipticalOrbit = true,
            enableSelfRotation = false,
            selfRotationSpeed = 0f,
            tierDistanceLevel = 2,
            distanceLightYears = 0.29f,
            orbitAngleDegrees = 150f,
            fixedEnergyCost = "150000",
            durationSeconds = 130,
            requiredScans = 4,
            minDataDrops = 1,
            maxDataDrops = 2,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Logistic_01.asset", 60),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Research_cost_discount_02.asset", 40)
            },
            minIridiumPerScan = 12,
            maxIridiumPerScan = 20,
            passiveIridiumPerHour = 24,
            requiredColonizationProbes = 3,
            colonizationEnergyCost = "450000",
            colonizationIridiumCost = 12,
            localEnergyPerSec = "220",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 9
        },
        new SectorDataSetup
        {
            id = "Sector_U_T2_03",
            targetName = "Gigante Gassoso Kelvin",
            description = "Colosso atmosferico ad altissima conduttività magnetica. Ricco di cluster metallici cristallizzati e giacimenti profondi.",
            iconPath = "Assets/Resources/Icons/saturn.png",
            celestialType = SectorCelestialType.GasGiant,
            kinematicType = SectorTargetSO.OrbitKinematicType.Auto,
            hasEllipticalOrbit = true,
            enableSelfRotation = false,
            selfRotationSpeed = 0f,
            tierDistanceLevel = 2,
            distanceLightYears = 0.44f,
            orbitAngleDegrees = 270f,
            fixedEnergyCost = "450000",
            durationSeconds = 180,
            requiredScans = 4,
            minDataDrops = 1,
            maxDataDrops = 2,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Research_cost_discount_01.asset", 60),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Offline_Production_02.asset", 40)
            },
            minIridiumPerScan = 16,
            maxIridiumPerScan = 28,
            passiveIridiumPerHour = 32,
            storyChapterPath = "Assets/Resources/Story_chapters/StoryChapter_2.asset",
            requiredColonizationProbes = 5,
            colonizationEnergyCost = "1350000",
            colonizationIridiumCost = 15,
            localEnergyPerSec = "400",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 12
        },

        // =====================================================================
        // TIER 3: SISTEMA ESTERNO (0.50 - 2.00 AL)
        // =====================================================================
        new SectorDataSetup
        {
            id = "Sector_U_T3_01",
            targetName = "Eco di Supernova Primordiale",
            description = "Resti espansi di una stella antichissima. Le sonde devono penetrare onde di shock cariche di isotopi pesanti.",
            iconPath = "Assets/Resources/Icons/astronomy.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.Auto,
            hasEllipticalOrbit = true,
            enableSelfRotation = false,
            selfRotationSpeed = 0f,
            tierDistanceLevel = 3,
            distanceLightYears = 0.72f,
            orbitAngleDegrees = 75f,
            fixedEnergyCost = "15000000",
            durationSeconds = 300,
            requiredScans = 4,
            minDataDrops = 1,
            maxDataDrops = 3,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Drone_cost_discount_02.asset", 55),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Spacecraft_Discount_02.asset", 45)
            },
            minIridiumPerScan = 28,
            maxIridiumPerScan = 52,
            passiveIridiumPerHour = 48,
            requiredColonizationProbes = 5,
            colonizationEnergyCost = "45000000",
            colonizationIridiumCost = 20,
            localEnergyPerSec = "1800",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 16
        },
        new SectorDataSetup
        {
            id = "Sector_U_T3_02",
            targetName = "Fenditura Gravitazionale",
            description = "Distorsione relativistica locale che comprime il tessuto spazio-temporale e libera immensi flussi di energia.",
            iconPath = "Assets/Resources/Icons/gravity.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.Auto,
            hasEllipticalOrbit = true,
            enableSelfRotation = false,
            selfRotationSpeed = 0f,
            tierDistanceLevel = 3,
            distanceLightYears = 1.25f,
            orbitAngleDegrees = 195f,
            fixedEnergyCost = "50000000",
            durationSeconds = 420,
            requiredScans = 5,
            minDataDrops = 1,
            maxDataDrops = 3,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Income_02.asset", 45),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Logistic_02.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Income_03.asset", 20)
            },
            minIridiumPerScan = 42,
            maxIridiumPerScan = 80,
            passiveIridiumPerHour = 65,
            requiredColonizationProbes = 5,
            colonizationEnergyCost = "150000000",
            colonizationIridiumCost = 25,
            localEnergyPerSec = "3500",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 22
        },
        new SectorDataSetup
        {
            id = "Sector_U_T3_03",
            targetName = "Nebulosa d'Iridio Puro",
            description = "Gigantesca concentrazione di particelle d'iridio cosmico in sospensione. Rendita economica eccezionale una volta tracciata.",
            iconPath = "Assets/Resources/Icons/iridium.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.Auto,
            hasEllipticalOrbit = true,
            enableSelfRotation = false,
            selfRotationSpeed = 0f,
            tierDistanceLevel = 3,
            distanceLightYears = 1.80f,
            orbitAngleDegrees = 320f,
            fixedEnergyCost = "180000000",
            durationSeconds = 560,
            requiredScans = 5,
            minDataDrops = 1,
            maxDataDrops = 3,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Reward_02.asset", 50),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Reward_03.asset", 25),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Spacecraft_Discount_03.asset", 25)
            },
            minIridiumPerScan = 65,
            maxIridiumPerScan = 120,
            passiveIridiumPerHour = 90,
            storyChapterPath = "Assets/Resources/Story_chapters/StoryChapter_3.asset",
            requiredColonizationProbes = 6,
            colonizationEnergyCost = "540000000",
            colonizationIridiumCost = 30,
            localEnergyPerSec = "7500",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 28
        },

        // =====================================================================
        // TIER 4: INTERSTELLARE / NUBE DI OORT (2.0+ AL)
        // =====================================================================
        new SectorDataSetup
        {
            id = "Sector_U_T4_01",
            targetName = "Soglia dell'Eliopausa",
            description = "Il confine estremo dove il vento stellare si arresta e inizia il vuoto cosmico incontaminato.",
            iconPath = "Assets/Resources/Icons/spaceship.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.Auto,
            hasEllipticalOrbit = true,
            enableSelfRotation = false,
            selfRotationSpeed = 0f,
            tierDistanceLevel = 4,
            distanceLightYears = 2.85f,
            orbitAngleDegrees = 95f,
            fixedEnergyCost = "5000000000",
            durationSeconds = 850,
            requiredScans = 5,
            minDataDrops = 2,
            maxDataDrops = 3,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Logistic_03.asset", 40),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Offline_Production_03.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Frequency_03.asset", 25)
            },
            minIridiumPerScan = 110,
            maxIridiumPerScan = 210,
            passiveIridiumPerHour = 135,
            requiredColonizationProbes = 6,
            colonizationEnergyCost = "15000000000",
            colonizationIridiumCost = 40,
            localEnergyPerSec = "25000",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 38
        },
        new SectorDataSetup
        {
            id = "Sector_U_T4_02",
            targetName = "Orizzonte Interstellare Zero",
            description = "Spazio aperto oltre i confini del sistema natale. Nodo strategico per la navigazione galattica profonda.",
            iconPath = "Assets/Resources/Icons/satellite.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.Auto,
            hasEllipticalOrbit = true,
            enableSelfRotation = false,
            selfRotationSpeed = 0f,
            tierDistanceLevel = 4,
            distanceLightYears = 3.70f,
            orbitAngleDegrees = 215f,
            fixedEnergyCost = "25000000000",
            durationSeconds = 1200,
            requiredScans = 6,
            minDataDrops = 2,
            maxDataDrops = 3,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Drone_cost_discount_03.asset", 50),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Research_cost_discount_03.asset", 50)
            },
            minIridiumPerScan = 160,
            maxIridiumPerScan = 300,
            passiveIridiumPerHour = 180,
            storyChapterPath = "Assets/Resources/Story_chapters/StoryChapter_4.asset",
            requiredColonizationProbes = 8,
            colonizationEnergyCost = "75000000000",
            colonizationIridiumCost = 55,
            localEnergyPerSec = "60000",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 50
        },
        new SectorDataSetup
        {
            id = "Sector_U_T4_03",
            targetName = "Stella Remota Helios Prime",
            description = "Stella iper-energetica ai margini della Nube di Oort. La costruzione della Sfera di Dyson al 100% apre un Wormhole spaziotemporale.",
            iconPath = "Assets/Resources/Icons/prompt.png",
            celestialType = SectorCelestialType.RemoteStar,
            kinematicType = SectorTargetSO.OrbitKinematicType.Auto,
            hasEllipticalOrbit = true,
            enableSelfRotation = false,
            selfRotationSpeed = 0f,
            tierDistanceLevel = 4,
            distanceLightYears = 4.65f,
            orbitAngleDegrees = 330f,
            fixedEnergyCost = "120000000000",
            durationSeconds = 1600,
            requiredScans = 6,
            minDataDrops = 2,
            maxDataDrops = 4,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Income_03.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Reward_04.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Drone_cost_discount_04.asset", 30)
            },
            minIridiumPerScan = 240,
            maxIridiumPerScan = 450,
            passiveIridiumPerHour = 260,
            storyChapterPath = "Assets/Resources/Story_chapters/StoryChapter_5.asset",
            requiredColonizationProbes = 20,
            colonizationEnergyCost = "360000000000",
            colonizationIridiumCost = 75,
            localEnergyPerSec = "150000",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 70,
            opensWormholeOnDysonCompletion = true
        },

        // =====================================================================
        // TIER 5: SPAZIO PROFONDO (CORPI STATICI)
        // =====================================================================
        new SectorDataSetup
        {
            id = "Sector_U_T5_01",
            targetName = "Anomalia Gravitazionale Oscura",
            description = "Singolarità errante nello spazio profondo. La dilatazione temporale comprime ore di produzione energetica in una Crono-Capsula.",
            iconPath = "Assets/Resources/Icons/gravity.png",
            celestialType = SectorCelestialType.Singularity,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 16f,
            tierDistanceLevel = 5,
            distanceLightYears = 12.5f,
            orbitAngleDegrees = 45f,
            fixedEnergyCost = "5000000000000",
            durationSeconds = 1800,
            requiredScans = 6,
            minDataDrops = 2,
            maxDataDrops = 4,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Frequency_04.asset", 50),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Offline_Production_04.asset", 50)
            },
            minIridiumPerScan = 400,
            maxIridiumPerScan = 750,
            passiveIridiumPerHour = 400,
            requiredColonizationProbes = 12,
            colonizationEnergyCost = "15000000000000",
            colonizationIridiumCost = 100,
            localEnergyPerSec = "500000",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 100,
            timeDilationSimulatedHours = 6.0f
        },
        new SectorDataSetup
        {
            id = "Sector_U_T5_02",
            targetName = "Relitto Antico Silente",
            description = "Megastruttura pre-umana immobile alla deriva tra le stelle. Custodisce archivi scientifici di unificazione fisica.",
            iconPath = "Assets/Resources/Icons/quantum-computing.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 23f,
            tierDistanceLevel = 5,
            distanceLightYears = 22.0f,
            orbitAngleDegrees = 165f,
            fixedEnergyCost = "50000000000000",
            durationSeconds = 2100,
            requiredScans = 6,
            minDataDrops = 2,
            maxDataDrops = 4,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Spacecraft_Discount_04.asset", 50),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Research_cost_discount_04.asset", 50)
            },
            minIridiumPerScan = 650,
            maxIridiumPerScan = 1200,
            passiveIridiumPerHour = 600,
            requiredColonizationProbes = 14,
            colonizationEnergyCost = "150000000000000",
            colonizationIridiumCost = 140,
            localEnergyPerSec = "1500000",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 140
        },
        new SectorDataSetup
        {
            id = "Sector_U_T5_03",
            targetName = "Il Cuore di Aetheris",
            description = "Il nucleo primordiale dello spazio profondo: una singolarità stazionaria che racchiude il mistero finale dell'universo.",
            iconPath = "Assets/Resources/Icons/iridium.png",
            celestialType = SectorCelestialType.Singularity,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 30f,
            tierDistanceLevel = 5,
            distanceLightYears = 35.0f,
            orbitAngleDegrees = 285f,
            fixedEnergyCost = "500000000000000",
            durationSeconds = 2400,
            requiredScans = 7,
            minDataDrops = 3,
            maxDataDrops = 4,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Income_04.asset", 50),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Logistic_04.asset", 50)
            },
            minIridiumPerScan = 1000,
            maxIridiumPerScan = 1800,
            passiveIridiumPerHour = 900,
            storyChapterPath = "Assets/Resources/Story_chapters/StoryChapter_6.asset",
            requiredColonizationProbes = 16,
            colonizationEnergyCost = "1500000000000000",
            colonizationIridiumCost = 200,
            localEnergyPerSec = "5000000",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 200,
            timeDilationSimulatedHours = 10.0f
        }
    };

    [MenuItem("Aetheris/Settori/Genera Settori Universali (Tier 1-5)")]
    public static void GenerateAllUniversalSectors()
    {
        CleanupLegacyPlanetFolders();

        if (!Directory.Exists(UNIVERSAL_SECTORS_PATH))
        {
            Directory.CreateDirectory(UNIVERSAL_SECTORS_PATH);
            AssetDatabase.Refresh();
        }

        List<SectorTargetSO> generatedList = new List<SectorTargetSO>();

        foreach (var def in UniversalSectors)
        {
            string assetPath = $"{UNIVERSAL_SECTORS_PATH}/{def.id}.asset";
            SectorTargetSO sector = AssetDatabase.LoadAssetAtPath<SectorTargetSO>(assetPath);
            bool isNew = false;

            if (sector == null)
            {
                sector = ScriptableObject.CreateInstance<SectorTargetSO>();
                isNew = true;
            }

            sector.id = def.id;
            sector.targetName = def.targetName;
            sector.description = def.description;
            sector.celestialType = def.celestialType;
            sector.kinematicType = def.kinematicType;
            sector.hasEllipticalOrbit = def.hasEllipticalOrbit;
            sector.enableSelfRotation = def.enableSelfRotation;
            sector.selfRotationSpeed = def.selfRotationSpeed;
            sector.associatedPlanetIndex = -1; // Universale per tutti i pianeti
            sector.tierDistanceLevel = def.tierDistanceLevel;
            sector.distanceLightYears = def.distanceLightYears;
            sector.orbitAngleDegrees = def.orbitAngleDegrees;
            sector.fixedEnergyCost = def.fixedEnergyCost;
            sector.durationSeconds = def.durationSeconds;
            sector.requiredScans = def.requiredScans;
            sector.minIridiumPerScan = def.minIridiumPerScan;
            sector.maxIridiumPerScan = def.maxIridiumPerScan;
            sector.passiveIridiumPerHour = def.passiveIridiumPerHour;

            sector.minEnergyPerScan = "0";
            sector.maxEnergyPerScan = "0";

            sector.requiredColonizationProbes = def.requiredColonizationProbes;
            sector.colonizationEnergyCost = def.colonizationEnergyCost;
            sector.colonizationIridiumCost = def.colonizationIridiumCost;
            sector.localEnergyPerSec = def.localEnergyPerSec;
            sector.colonyShipmentIntervalMinutes = def.colonyShipmentIntervalMinutes;
            sector.colonyShipmentIridiumAmount = def.colonyShipmentIridiumAmount;
            sector.opensWormholeOnDysonCompletion = def.opensWormholeOnDysonCompletion;
            if (def.timeDilationSimulatedHours > 0f)
            {
                sector.timeDilationSimulatedHours = def.timeDilationSimulatedHours;
            }

            if (!string.IsNullOrEmpty(def.storyChapterPath))
            {
                sector.unlockedStoryChapter = AssetDatabase.LoadAssetAtPath<StoryChapterSO>(def.storyChapterPath);
            }
            else
            {
                sector.unlockedStoryChapter = null;
            }

            if (!string.IsNullOrEmpty(def.iconPath))
            {
                sector.icon = AssetDatabase.LoadAssetAtPath<Sprite>(def.iconPath);
            }

            sector.minDataDrops = Mathf.Max(1, def.minDataDrops);
            sector.maxDataDrops = Mathf.Max(sector.minDataDrops, def.maxDataDrops);

            if (sector.theoryPool == null)
            {
                sector.theoryPool = new List<SectorTargetSO.SectorTheoryPoolItem>();
            }
            else
            {
                sector.theoryPool.Clear();
            }

            if (def.theories != null)
            {
                foreach (var tDef in def.theories)
                {
                    if (string.IsNullOrEmpty(tDef.theoryPath)) continue;
                    var theoryAsset = AssetDatabase.LoadAssetAtPath<PhysicalTheorySO>(tDef.theoryPath);
                    if (theoryAsset != null)
                    {
                        sector.theoryPool.Add(new SectorTargetSO.SectorTheoryPoolItem
                        {
                            theory = theoryAsset,
                            dropWeight = tDef.dropWeight > 0 ? tDef.dropWeight : 50
                        });
                    }
                    else
                    {
                        Debug.LogWarning($"[SectorGeneratorTool] Teoria non trovata al path: {tDef.theoryPath}");
                    }
                }
            }

            if (isNew)
            {
                AssetDatabase.CreateAsset(sector, assetPath);
            }
            else
            {
                EditorUtility.SetDirty(sector);
            }

            generatedList.Add(sector);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[Aetheris] Generazione settori universali completata: {generatedList.Count} destinazioni (Tier 1-5) in {UNIVERSAL_SECTORS_PATH}.");
        AssignSectorsToDroneManager(generatedList);
    }

    private static void CleanupLegacyPlanetFolders()
    {
        bool removedAny = false;
        for (int p = 1; p <= 6; p++)
        {
            string legacyFolder = $"{BASE_SECTORS_PATH}/Planet_{p}";
            if (AssetDatabase.IsValidFolder(legacyFolder))
            {
                AssetDatabase.DeleteAsset(legacyFolder);
                removedAny = true;
            }
            else if (Directory.Exists(legacyFolder))
            {
                Directory.Delete(legacyFolder, true);
                string metaPath = legacyFolder + ".meta";
                if (File.Exists(metaPath)) File.Delete(metaPath);
                removedAny = true;
            }
        }

        if (removedAny)
        {
            AssetDatabase.Refresh();
            Debug.Log("[Aetheris] Rimosse le cartelle legacy Planet_1..Planet_6 da Assets/Resources/Sectors.");
        }
    }

    [MenuItem("Aetheris/Settori/Assegna Tutti i Settori a DroneManager")]
    public static void AssignExistingSectorsToDroneManager()
    {
        List<SectorTargetSO> sectors = new List<SectorTargetSO>();
        string[] guids = AssetDatabase.FindAssets("t:SectorTargetSO", new[] { BASE_SECTORS_PATH });

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            SectorTargetSO s = AssetDatabase.LoadAssetAtPath<SectorTargetSO>(path);
            if (s != null && !sectors.Contains(s))
            {
                sectors.Add(s);
            }
        }

        AssignSectorsToDroneManager(sectors);
    }

    private static void AssignSectorsToDroneManager(List<SectorTargetSO> sectors)
    {
        sectors.Sort((a, b) =>
        {
            if (a.tierDistanceLevel != b.tierDistanceLevel)
                return a.tierDistanceLevel.CompareTo(b.tierDistanceLevel);
            return string.Compare(a.id, b.id, System.StringComparison.Ordinal);
        });

        // 1. Cerca DroneManager nella scena attiva
        DroneManager sceneDroneManager = Object.FindFirstObjectByType<DroneManager>();
        if (sceneDroneManager != null)
        {
            Undo.RecordObject(sceneDroneManager, "Assign Universal Sectors to DroneManager");
            sceneDroneManager.allSectors = new List<SectorTargetSO>(sectors);
            EditorUtility.SetDirty(sceneDroneManager);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sceneDroneManager.gameObject.scene);
            Debug.Log($"[Aetheris] Assegnati {sectors.Count} settori universali al DroneManager nella scena attiva.");
        }

        // 2. Aggiorna Core_Systems.prefab (DroneManager.allSectors + HolographicMap3DController.maxTiers)
        string coreSystemsPath = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";
        GameObject coreSystemsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(coreSystemsPath);
        if (coreSystemsPrefab != null)
        {
            bool prefabModified = false;

            DroneManager prefabDroneManager = coreSystemsPrefab.GetComponentInChildren<DroneManager>(true);
            if (prefabDroneManager != null)
            {
                SerializedObject serializedObj = new SerializedObject(prefabDroneManager);
                SerializedProperty prop = serializedObj.FindProperty("allSectors");
                if (prop != null)
                {
                    prop.ClearArray();
                    for (int i = 0; i < sectors.Count; i++)
                    {
                        prop.InsertArrayElementAtIndex(i);
                        prop.GetArrayElementAtIndex(i).objectReferenceValue = sectors[i];
                    }
                    serializedObj.ApplyModifiedProperties();
                    prefabModified = true;
                    Debug.Log($"[Aetheris] Assegnati {sectors.Count} settori universali al DroneManager nel prefab Core_Systems.");
                }
            }

            HolographicMap3DController prefabHoloMap = coreSystemsPrefab.GetComponentInChildren<HolographicMap3DController>(true);
            if (prefabHoloMap != null)
            {
                SerializedObject holoSo = new SerializedObject(prefabHoloMap);
                SerializedProperty maxTiersProp = holoSo.FindProperty("maxTiers");
                if (maxTiersProp != null && maxTiersProp.intValue < DroneManager.DEFAULT_MAX_TIERS)
                {
                    maxTiersProp.intValue = DroneManager.DEFAULT_MAX_TIERS;
                    holoSo.ApplyModifiedProperties();
                    prefabModified = true;
                    Debug.Log($"[Aetheris] Aggiornato maxTiers a {DroneManager.DEFAULT_MAX_TIERS} su HolographicMap3DController in Core_Systems.prefab.");
                }
            }

            if (prefabModified)
            {
                PrefabUtility.SavePrefabAsset(coreSystemsPrefab);
            }
        }
    }
}
#endif
