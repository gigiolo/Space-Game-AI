// --- File: _Scripts\SaveData.cs ---
using System;
using System.Collections.Generic;

public enum GameFlowState
{
    OrbitingPlanet,
    InterplanetaryTransit
}

[Serializable]
public class SaveData
{
    public const int CURRENT_SAVE_VERSION = 2;

    // --- VERSIONING & INTEGRITÀ ---
    // Inizializzato a 0 per distinguere i salvataggi legacy/raw da quelli firmati da SaveManager.Save().
    public int saveVersion = 0;
    public string integrityHash = "";

    public string lastSaveTime;

    // --- PRIMA SESSIONE & TUTORIAL ---
    public bool isFirstSession = true;
    public bool isIntroCompleted = false;
    public bool isTutorialCompleted = false;
    public bool areTutorialHintsEnabled = true;
    public bool tutContextAsteroid = false;
    public bool tutContextHangar = false;
    public bool tutContextBottleneck = false;
    public bool tutContextPlanet = false;
    public bool tutContextTheory = false;
    public bool tutContextInfoButtons = false;

    // --- OBIETTIVI TUTORIAL / PROGRESSIONE HUD ---
    public int currentObjectiveIndex = 0;
    public List<string> completedObjectiveIds = new List<string>();
    public List<string> claimedObjectiveIds = new List<string>();
    public bool isObjectiveTrackCompleted = false;

    // --- FLUSSO DI GIOCO & TRASFERIMENTO ORBITALE ---
    public GameFlowState flowState = GameFlowState.OrbitingPlanet;
    public string currentPlanetId = "endiora";
    public string targetPlanetId = "pyros-k4";
    public long transitStartTimestampUTC = 0;
    public float transitDurationSeconds = 14400f; // es. 4 ore di default

    // --- MODULI STAZIONE ORBITALE (Prestigio Permanente) ---
    public int stationLogisticsBayLevel = 1;
    public int stationCommunicationLevel = 1;
    public int stationOrbitalLabLevel = 1;
    public int orbitalStationVisualStage = -1;
    public int[] modularStationSectionLevels = new int[8];
    public int stationVaultLevel = 0;
    public int stationSolarLevel = 0;
    public int stationCondenserLevel = 0;
    public int stationAstrolabeLevel = 0;
    public List<string> purchasedStationPieces = new List<string>();
    public List<StationConstructionSaveData> activeStationConstructions = new List<StationConstructionSaveData>();

    // --- ECONOMIA BASE ---
    public string currentEnergy;
    public string lifetimeEarnings;
    public int emitterCount;
    public int logisticsLevel;

    // --- TERMODINAMICA ---
    public float currentTemperature = 0f;
    public float coolingResearchBonus = 0f;
    
    // --- ROTAZIONE ---
    public float sunRotationY;

    // --- RICERCHE & NAVI ---
    public List<ResearchSaveData> researches = new List<ResearchSaveData>();
    public List<ResearchSaveData> spaceships = new List<ResearchSaveData>();

    // --- PERMANENTI (Prestigio) & STATISTICHE GLOBALI ---
    public string scientificNodes; 
    public string totalLifetimeEarnings;
    public int asteroidsDestroyed;
    public int probesSent;

    // --- VALUTE SPECIALI ---
    [System.Obsolete("Deprecato: il gioco utilizza unicamente pureIridium. Mantenuto per retrocompatibilità caricamento vecchi salvataggi.")]
    public string rawIridium;
    public string pureIridium;
    public string quantumManipulators; 

    // --- VISUALS ---
    public List<string> cityLightPositions = new List<string>();

    // --- DAILY GIFT (DEPRECATO - SISTEMA RIMOSSO) ---
    [System.Obsolete("Deprecato: il sistema di regali giornalieri e le relative notifiche sono stati rimossi. Mantenuto solo per retrocompatibilità caricamento vecchi salvataggi.")]
    public string dailyGiftLastClaimedTimestamp;
    [System.Obsolete("Deprecato: il sistema di regali giornalieri e le relative notifiche sono stati rimossi. Mantenuto solo per retrocompatibilità caricamento vecchi salvataggi.")]
    public int dailyGiftCurrentDayIndex;

    // --- PLANET TRAVEL ---
    public int currentPlanetIndex;
    public bool isPreparingForLaunch;
    public string launchPreparationProgress;
    public string lockedLaunchRequirement; 
    public bool isTraveling;
    public string travelStartTimeBinary;
    public double lockedTravelDuration; 

    // --- LAUNCH SITE ---
    public string launchSitePosition; 

    // --- TEORIE FISICHE ED ESPLORAZIONE ---
    public List<TheorySaveData> discoveredTheories = new List<TheorySaveData>();
    public List<string> activeTheories = new List<string>(); 
    public List<DroneSaveData> activeDrones = new List<DroneSaveData>();
    public List<SectorProgressSaveData> sectorProgresses = new List<SectorProgressSaveData>();
}

[Serializable]
public class SectorProgressSaveData
{
    public string sectorId;
    public int currentScans;
    public bool isCompleted;

    // --- COLONIZZAZIONE ED AVAMPOSTO ---
    public int currentColonizationProbes = 0;
    public bool isColonized = false;
    public float colonyShipmentTimer = 0f;
    public string assignedTargetSectorId = "";
    public string accumulatedLocalEnergy = "0";
    public long lastEnergyUpdateTimestampUTC = 0;
    public float dysonSphereProgress = 0f;
    public bool isWormholeOpen = false;
}

[Serializable]
public class ResearchSaveData
{
    public string id;   
    public int level;   
}

[Serializable]
public class DroneSaveData
{
    public int slotIndex;
    public string sectorTargetID; 
    public string launchTimeBinary; 
    public string returnTimeBinary; 
    public string activeEventId = "";
    public string launchConditionId = "";
    public float conditionIridiumMultiplier = 1.0f;
    public float conditionScanMultiplier = 1.0f;
    public DroneMissionType missionType = DroneMissionType.Exploration;
}

[Serializable]
public class TheorySaveData
{
    public string id;
    public int level;
    public int accumulatedData; 
}

[Serializable]
public class StationConstructionSaveData
{
    public string pieceId;
    public int targetLevel;
    public long startTimestampUTC;
    public float durationSeconds;
}