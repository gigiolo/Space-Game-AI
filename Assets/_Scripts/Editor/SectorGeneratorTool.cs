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
        // TIER 1: LIMITE INTERSTELLARE (0.50 - 1.00 AL)
        // =====================================================================
        new SectorDataSetup
        {
            id = "Sector_U_T1_01",
            targetName = "Nube di Oort Esterna",
            description = "Fascia ghiacciata di planetesimi primordiali ben oltre l'influenza del sistema stellare. Ideale per collaudare i sensori interstellari delle prime sonde.",
            iconPath = "Assets/Resources/Icons/geology.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 14f,
            tierDistanceLevel = 1,
            distanceLightYears = 0.50f,
            orbitAngleDegrees = 45f,
            fixedEnergyCost = "150",
            durationSeconds = 25,
            requiredScans = 2,
            minDataDrops = 2,
            maxDataDrops = 3,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Cooling_01.asset", 25),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Frequency_01.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Emitter_Growth_01.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Probe_Duration_01.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Tap_Efficiency_01.asset", 15)
            },
            minIridiumPerScan = 4,
            maxIridiumPerScan = 6,
            passiveIridiumPerHour = 30,
            requiredColonizationProbes = 2,
            colonizationEnergyCost = "400",
            colonizationIridiumCost = 5,
            localEnergyPerSec = "2",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 5
        },
        new SectorDataSetup
        {
            id = "Sector_U_T1_02",
            targetName = "Anomalia Magnetica Beta",
            description = "Vortice interstellare di correnti ioniche alla deriva nel vuoto esterno. Nasconde un giacimento metallico ad alta purezza.",
            iconPath = "Assets/Resources/Icons/atomic.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 18f,
            tierDistanceLevel = 1,
            distanceLightYears = 0.75f,
            orbitAngleDegrees = 165f,
            fixedEnergyCost = "600",
            durationSeconds = 40,
            requiredScans = 2,
            minDataDrops = 2,
            maxDataDrops = 3,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Drone_cost_discount_01.asset", 25),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Offline_Production_01.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Probe_Reward_01.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Logistic_01.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Reward_01.asset", 15)
            },
            minIridiumPerScan = 6,
            maxIridiumPerScan = 10,
            passiveIridiumPerHour = 48,
            requiredColonizationProbes = 2,
            colonizationEnergyCost = "1600",
            colonizationIridiumCost = 8,
            localEnergyPerSec = "8",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 8
        },
        new SectorDataSetup
        {
            id = "Sector_U_T1_03",
            targetName = "Pozzo Gravitazionale Primario",
            description = "Singolarità minore ai confini dello spazio interstellare prossimo dove si accumulano frammenti ad alto contenuto di Iridio primordiale.",
            iconPath = "Assets/Resources/Icons/gravity.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 22f,
            tierDistanceLevel = 1,
            distanceLightYears = 1.00f,
            orbitAngleDegrees = 285f,
            fixedEnergyCost = "2500",
            durationSeconds = 60,
            requiredScans = 3,
            minDataDrops = 2,
            maxDataDrops = 3,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Income_01.asset", 25),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Spacecraft_Discount_01.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Emitter_Cap_01.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Research_cost_discount_01.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Scientific_Nodes_01.asset", 15)
            },
            minIridiumPerScan = 10,
            maxIridiumPerScan = 14,
            passiveIridiumPerHour = 72,
            storyChapterPath = "Assets/Resources/Story_chapters/StoryChapter_1.asset",
            requiredColonizationProbes = 3,
            colonizationEnergyCost = "6000",
            colonizationIridiumCost = 12,
            localEnergyPerSec = "25",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 12
        },

        // =====================================================================
        // TIER 2: STELLE VICINE (2.00 - 4.00 AL)
        // =====================================================================
        new SectorDataSetup
        {
            id = "Sector_U_T2_01",
            targetName = "Campi di Polvere Ionizzata",
            description = "Vasta distesa di plasma rarefatto tra i sistemi stellari vicini. La densità dei flussi richiede scansioni reiterate.",
            iconPath = "Assets/Resources/Icons/atomic.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 15f,
            tierDistanceLevel = 2,
            distanceLightYears = 2.00f,
            orbitAngleDegrees = 30f,
            fixedEnergyCost = "2.5e4",
            durationSeconds = 90,
            requiredScans = 3,
            minDataDrops = 2,
            maxDataDrops = 4,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Reward_02.asset", 25),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Frequency_02.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Emitter_Growth_02.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Probe_Duration_02.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Tap_Efficiency_02.asset", 15)
            },
            minIridiumPerScan = 18,
            maxIridiumPerScan = 28,
            passiveIridiumPerHour = 120,
            requiredColonizationProbes = 2,
            colonizationEnergyCost = "6e4",
            colonizationIridiumCost = 15,
            localEnergyPerSec = "300",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 20
        },
        new SectorDataSetup
        {
            id = "Sector_U_T2_02",
            targetName = "Fronte di Radiazione di Proxima",
            description = "Fascio energetico emesso da una stella nana vicina. La mappatura completa stabilizza le rotte per i convogli interstellari.",
            iconPath = "Assets/Resources/Icons/satellite.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 20f,
            tierDistanceLevel = 2,
            distanceLightYears = 3.00f,
            orbitAngleDegrees = 150f,
            fixedEnergyCost = "1.4e5",
            durationSeconds = 135,
            requiredScans = 3,
            minDataDrops = 2,
            maxDataDrops = 4,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Logistic_02.asset", 25),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Research_cost_discount_02.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Probe_Reward_02.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Drone_cost_discount_02.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Income_02.asset", 15)
            },
            minIridiumPerScan = 28,
            maxIridiumPerScan = 42,
            passiveIridiumPerHour = 180,
            requiredColonizationProbes = 3,
            colonizationEnergyCost = "3.5e5",
            colonizationIridiumCost = 20,
            localEnergyPerSec = "1500",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 30
        },
        new SectorDataSetup
        {
            id = "Sector_U_T2_03",
            targetName = "Gigante Gassoso Kelvin",
            description = "Esopianeta errante ad altissima conduttività magnetica alla deriva tra le stelle vicine. Ricco di cluster metallici cristallizzati.",
            iconPath = "Assets/Resources/Icons/saturn.png",
            celestialType = SectorCelestialType.GasGiant,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 24f,
            tierDistanceLevel = 2,
            distanceLightYears = 4.00f,
            orbitAngleDegrees = 270f,
            fixedEnergyCost = "8e5",
            durationSeconds = 180,
            requiredScans = 3,
            minDataDrops = 2,
            maxDataDrops = 4,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Offline_Production_02.asset", 25),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Spacecraft_Discount_02.asset", 25),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Emitter_Cap_02.asset", 25),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Scientific_Nodes_02.asset", 25)
            },
            minIridiumPerScan = 40,
            maxIridiumPerScan = 60,
            passiveIridiumPerHour = 270,
            storyChapterPath = "Assets/Resources/Story_chapters/StoryChapter_2.asset",
            requiredColonizationProbes = 3,
            colonizationEnergyCost = "2e6",
            colonizationIridiumCost = 25,
            localEnergyPerSec = "8000",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 45
        },

        // =====================================================================
        // TIER 3: BRACCIO LOCALE (5.00 - 8.00 AL)
        // =====================================================================
        new SectorDataSetup
        {
            id = "Sector_U_T3_01",
            targetName = "Eco di Supernova Primordiale",
            description = "Resti espansi di una stella antichissima nel Braccio Locale. Le sonde devono penetrare onde di shock cariche di isotopi pesanti.",
            iconPath = "Assets/Resources/Icons/astronomy.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 16f,
            tierDistanceLevel = 3,
            distanceLightYears = 5.00f,
            orbitAngleDegrees = 75f,
            fixedEnergyCost = "5e10",
            durationSeconds = 240,
            requiredScans = 3,
            minDataDrops = 3,
            maxDataDrops = 4,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Drone_cost_discount_03.asset", 30),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Spacecraft_Discount_03.asset", 30),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Probe_Duration_03.asset", 20),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Tap_Efficiency_03.asset", 20)
            },
            minIridiumPerScan = 80,
            maxIridiumPerScan = 130,
            passiveIridiumPerHour = 480,
            requiredColonizationProbes = 3,
            colonizationEnergyCost = "1.5e11",
            colonizationIridiumCost = 40,
            localEnergyPerSec = "5e8",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 80
        },
        new SectorDataSetup
        {
            id = "Sector_U_T3_02",
            targetName = "Fenditura Gravitazionale",
            description = "Distorsione relativistica nello spazio aperto del Braccio Locale che comprime il tessuto spazio-temporale e libera immensi flussi di energia.",
            iconPath = "Assets/Resources/Icons/gravity.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 21f,
            tierDistanceLevel = 3,
            distanceLightYears = 6.50f,
            orbitAngleDegrees = 195f,
            fixedEnergyCost = "5e11",
            durationSeconds = 360,
            requiredScans = 4,
            minDataDrops = 3,
            maxDataDrops = 4,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Income_03.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Logistic_03.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Emitter_Growth_03.asset", 30)
            },
            minIridiumPerScan = 130,
            maxIridiumPerScan = 210,
            passiveIridiumPerHour = 720,
            requiredColonizationProbes = 3,
            colonizationEnergyCost = "1.5e12",
            colonizationIridiumCost = 60,
            localEnergyPerSec = "5e9",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 120
        },
        new SectorDataSetup
        {
            id = "Sector_U_T3_03",
            targetName = "Nebulosa d'Iridio Puro",
            description = "Gigantesca concentrazione di particelle d'iridio cosmico in sospensione tra le stelle. Rendita economica eccezionale una volta tracciata.",
            iconPath = "Assets/Resources/Icons/iridium.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 26f,
            tierDistanceLevel = 3,
            distanceLightYears = 8.00f,
            orbitAngleDegrees = 320f,
            fixedEnergyCost = "5e12",
            durationSeconds = 480,
            requiredScans = 4,
            minDataDrops = 3,
            maxDataDrops = 4,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Reward_03.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Probe_Reward_03.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Emitter_Cap_03.asset", 30)
            },
            minIridiumPerScan = 200,
            maxIridiumPerScan = 320,
            passiveIridiumPerHour = 1080,
            storyChapterPath = "Assets/Resources/Story_chapters/StoryChapter_3.asset",
            requiredColonizationProbes = 4,
            colonizationEnergyCost = "1.5e13",
            colonizationIridiumCost = 80,
            localEnergyPerSec = "5e10",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 180
        },

        // =====================================================================
        // TIER 4: SPAZIO PROFONDO (9.00 - 11.20 AL)
        // =====================================================================
        new SectorDataSetup
        {
            id = "Sector_U_T4_01",
            targetName = "Cimitero Stellare Remoto",
            description = "Ammasso silenzioso di nane bianche e resti stellari nel vuoto profondo, ricco di leghe pesanti e dati cosmologici.",
            iconPath = "Assets/Resources/Icons/spaceship.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 17f,
            tierDistanceLevel = 4,
            distanceLightYears = 9.00f,
            orbitAngleDegrees = 95f,
            fixedEnergyCost = "5e17",
            durationSeconds = 600,
            requiredScans = 4,
            minDataDrops = 3,
            maxDataDrops = 5,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Offline_Production_03.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Frequency_03.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Scientific_Nodes_03.asset", 30)
            },
            minIridiumPerScan = 380,
            maxIridiumPerScan = 600,
            passiveIridiumPerHour = 1920,
            requiredColonizationProbes = 4,
            colonizationEnergyCost = "1.5e18",
            colonizationIridiumCost = 120,
            localEnergyPerSec = "5e15",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 320
        },
        new SectorDataSetup
        {
            id = "Sector_U_T4_02",
            targetName = "Orizzonte Interstellare Zero",
            description = "Crocevia galattico nello spazio profondo oltre il Braccio Locale. Nodo strategico per la navigazione remota.",
            iconPath = "Assets/Resources/Icons/satellite.png",
            celestialType = SectorCelestialType.StandardBody,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 22f,
            tierDistanceLevel = 4,
            distanceLightYears = 10.00f,
            orbitAngleDegrees = 215f,
            fixedEnergyCost = "5e18",
            durationSeconds = 840,
            requiredScans = 4,
            minDataDrops = 3,
            maxDataDrops = 5,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Research_cost_discount_03.asset", 30),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Drone_cost_discount_04.asset", 25),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Probe_Duration_04.asset", 25),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Tap_Efficiency_04.asset", 20)
            },
            minIridiumPerScan = 550,
            maxIridiumPerScan = 900,
            passiveIridiumPerHour = 2880,
            storyChapterPath = "Assets/Resources/Story_chapters/StoryChapter_4.asset",
            requiredColonizationProbes = 4,
            colonizationEnergyCost = "1.5e19",
            colonizationIridiumCost = 160,
            localEnergyPerSec = "5e16",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 480
        },
        new SectorDataSetup
        {
            id = "Sector_U_T4_03",
            targetName = "Stella Remota Helios Prime",
            description = "Stella iper-energetica isolata nello spazio profondo. La costruzione della Sfera di Dyson al 100% apre un Wormhole spaziotemporale.",
            iconPath = "Assets/Resources/Icons/prompt.png",
            celestialType = SectorCelestialType.RemoteStar,
            kinematicType = SectorTargetSO.OrbitKinematicType.StationarySpaceObject,
            hasEllipticalOrbit = false,
            enableSelfRotation = true,
            selfRotationSpeed = 28f,
            tierDistanceLevel = 4,
            distanceLightYears = 11.20f,
            orbitAngleDegrees = 330f,
            fixedEnergyCost = "5e19",
            durationSeconds = 1080,
            requiredScans = 4,
            minDataDrops = 3,
            maxDataDrops = 5,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Reward_04.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Probe_Reward_04.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Emitter_Growth_04.asset", 30)
            },
            minIridiumPerScan = 800,
            maxIridiumPerScan = 1300,
            passiveIridiumPerHour = 4200,
            storyChapterPath = "Assets/Resources/Story_chapters/StoryChapter_5.asset",
            requiredColonizationProbes = 5,
            colonizationEnergyCost = "1.5e20",
            colonizationIridiumCost = 220,
            localEnergyPerSec = "5e17",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 700,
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
            fixedEnergyCost = "5e25",
            durationSeconds = 1200,
            requiredScans = 4,
            minDataDrops = 4,
            maxDataDrops = 6,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Asteroid_Frequency_04.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Offline_Production_04.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Scientific_Nodes_04.asset", 30)
            },
            minIridiumPerScan = 1800,
            maxIridiumPerScan = 2800,
            passiveIridiumPerHour = 10800,
            requiredColonizationProbes = 4,
            colonizationEnergyCost = "1.5e26",
            colonizationIridiumCost = 400,
            localEnergyPerSec = "5e23",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 1800,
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
            fixedEnergyCost = "5e29",
            durationSeconds = 1500,
            requiredScans = 4,
            minDataDrops = 4,
            maxDataDrops = 6,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Spacecraft_Discount_04.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Research_cost_discount_04.asset", 35),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Emitter_Cap_04.asset", 30)
            },
            minIridiumPerScan = 3200,
            maxIridiumPerScan = 4800,
            passiveIridiumPerHour = 19200,
            requiredColonizationProbes = 5,
            colonizationEnergyCost = "1.5e30",
            colonizationIridiumCost = 650,
            localEnergyPerSec = "5e27",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 3200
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
            fixedEnergyCost = "5e33",
            durationSeconds = 1800,
            requiredScans = 5,
            minDataDrops = 4,
            maxDataDrops = 6,
            theories = new[]
            {
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Income_04.asset", 50),
                new TheoryDropSetup("Assets/Resources/Physical_Theory/Theory_Logistic_04.asset", 50)
            },
            minIridiumPerScan = 6000,
            maxIridiumPerScan = 9000,
            passiveIridiumPerHour = 36000,
            storyChapterPath = "Assets/Resources/Story_chapters/StoryChapter_6.asset",
            requiredColonizationProbes = 6,
            colonizationEnergyCost = "1.5e34",
            colonizationIridiumCost = 1000,
            localEnergyPerSec = "5e31",
            colonyShipmentIntervalMinutes = 10f,
            colonyShipmentIridiumAmount = 6000,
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
