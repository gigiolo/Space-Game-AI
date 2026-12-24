// --- File: _Scripts/Tutorial/TutorialObjectiveModels.cs ---
using System;
using System.Collections.Generic;

public enum TutorialObjectiveType
{
    ReachEmitters,
    BuyLogisticsResearch,
    BuildStationModule,
    DestroyAsteroids,
    LaunchProbe,
    UpgradeAndEquipTheory,
    StartPlanetTravelOrReachPlanet
}

public enum TutorialRewardType
{
    None,
    InstantCooldown,
    DynamicEnergy,
    PureIridium,
    SampleTheoryData
}

public enum TutorialHighlightTarget
{
    None,
    EnergyButton,
    ResearchTab,
    StationTab,
    HangarButton,
    ArtifactsButton,
    PlanetStatusButton
}

[Serializable]
public class TutorialObjectiveDefinition
{
    public string id;
    public string hudTitle;
    public string terminalHint;
    public TutorialObjectiveType objectiveType;
    public string targetPieceId;
    public int targetCount = 1;
    public TutorialRewardType rewardType = TutorialRewardType.None;
    public double rewardAmount = 0;
    public double minimumEnergyReward = 0;
    public string rewardLabel;
    public TutorialHighlightTarget highlightTarget = TutorialHighlightTarget.None;
    public bool autoAdvanceWithoutClaim = true;
}

public struct TutorialObjectiveSnapshot
{
    public bool isVisible;
    public bool isTrackCompleted;
    public bool isFTUEPhase;
    public string stepCategoryLabel;
    public int stepIndex;
    public int totalSteps;
    public TutorialObjectiveDefinition currentObjective;
    public int currentProgress;
    public int targetProgress;
    public float progressRatio;
    public string progressLabel;
    public bool isUnderConstruction;
    public bool isCompletedPendingClaim;
    public string formattedReward;
    public string hintText;
    public bool autoOpenHintDrawer;
}

public static class TutorialObjectiveDefaults
{
    public static List<TutorialObjectiveDefinition> CreateDefaultOnboardingObjectives()
    {
        return new List<TutorialObjectiveDefinition>
        {
            new TutorialObjectiveDefinition
            {
                id = "obj_emitters_5",
                hudTitle = "Espandi la rete fino a 5 Emettitori",
                terminalHint = "Acquista 'Protocolli di espansione' dal Menù ricerche {icon:ricerche}",
                objectiveType = TutorialObjectiveType.ReachEmitters,
                targetCount = 5,
                rewardType = TutorialRewardType.None,
                rewardAmount = 0,
                rewardLabel = "",
                highlightTarget = TutorialHighlightTarget.EnergyButton
            },
            new TutorialObjectiveDefinition
            {
                id = "obj_logistics_1",
                hudTitle = "Potenzia la capacità Logistica",
                terminalHint = "Espandi la rete logistica sviluppando 'Condotti di trasporto' dal Menù ricerche {icon:ricerche}",
                objectiveType = TutorialObjectiveType.BuyLogisticsResearch,
                targetCount = 1,
                rewardType = TutorialRewardType.None,
                rewardAmount = 0,
                minimumEnergyReward = 0,
                rewardLabel = "",
                highlightTarget = TutorialHighlightTarget.ResearchTab
            },
            new TutorialObjectiveDefinition
            {
                id = "obj_vault_1",
                hudTitle = "Costruisci il Magazzino Iridio (Liv. 1)",
                terminalHint = "Costruisci il 'magazzino per l'iridio' dal Menù ricerche {icon:ricerche}",
                objectiveType = TutorialObjectiveType.BuildStationModule,
                targetPieceId = "mod_vault",
                targetCount = 1,
                rewardType = TutorialRewardType.None,
                rewardAmount = 0,
                minimumEnergyReward = 0,
                rewardLabel = "",
                highlightTarget = TutorialHighlightTarget.StationTab
            },
            new TutorialObjectiveDefinition
            {
                id = "obj_asteroid_1",
                hudTitle = "Intercetta 1 Asteroide in orbita",
                terminalHint = "Fai esplodere un frammento di asteroide in orbita per estrarre iridio puro.",
                objectiveType = TutorialObjectiveType.DestroyAsteroids,
                targetCount = 1,
                rewardType = TutorialRewardType.None,
                rewardAmount = 0,
                rewardLabel = "",
                highlightTarget = TutorialHighlightTarget.None
            },
            new TutorialObjectiveDefinition
            {
                id = "obj_dock_1",
                hudTitle = "Costruisci il Dock Sonde (Liv. 1)",
                terminalHint = "Aumenta la produzione di energia e costruisci il 'dock per le sonde' dal Menù ricerche {icon:ricerche}",
                objectiveType = TutorialObjectiveType.BuildStationModule,
                targetPieceId = "probe_dock",
                targetCount = 1,
                rewardType = TutorialRewardType.None,
                rewardAmount = 0,
                minimumEnergyReward = 0,
                rewardLabel = "",
                highlightTarget = TutorialHighlightTarget.StationTab
            },
            new TutorialObjectiveDefinition
            {
                id = "obj_probe_1",
                hudTitle = "Invia una Sonda dall'Hangar",
                terminalHint = "Esplora la mappa spaziale {icon:hangar} e lancia una sonda.",
                objectiveType = TutorialObjectiveType.LaunchProbe,
                targetCount = 1,
                rewardType = TutorialRewardType.None,
                rewardAmount = 0,
                rewardLabel = "",
                highlightTarget = TutorialHighlightTarget.HangarButton
            },
            new TutorialObjectiveDefinition
            {
                id = "obj_astrolabe_1",
                hudTitle = "Costruisci la Sfera Dati Fisici (Liv. 1)",
                terminalHint = "Sono stati generati dei dati. Aumenta la produzione di energia e siluppa la 'sfera dati fisici' dal Menù ricerche {icon:ricerche} per poterli analizzare.",
                objectiveType = TutorialObjectiveType.BuildStationModule,
                targetPieceId = "mod_astrolabe",
                targetCount = 1,
                rewardType = TutorialRewardType.None,
                rewardAmount = 0,
                rewardLabel = "",
                highlightTarget = TutorialHighlightTarget.StationTab
            },
            new TutorialObjectiveDefinition
            {
                id = "obj_theory_equip",
                hudTitle = "Sviluppa ed equipaggia una Teoria",
                terminalHint = "Sviluppa una teoria fisica dal Menù ricerche {icon:ricerche} e equipaggiala nello slot attivo.",
                objectiveType = TutorialObjectiveType.UpgradeAndEquipTheory,
                targetCount = 1,
                rewardType = TutorialRewardType.None,
                rewardAmount = 0,
                rewardLabel = "",
                highlightTarget = TutorialHighlightTarget.ArtifactsButton
            },
            new TutorialObjectiveDefinition
            {
                id = "obj_ring_1",
                hudTitle = "Costruisci il 1° segmento Anello Orbitale",
                terminalHint = "Inizia la costruzione dell'anello orbitale dal Menù ricerche {icon:ricerche}",
                objectiveType = TutorialObjectiveType.BuildStationModule,
                targetPieceId = "orbital_ring",
                targetCount = 1,
                rewardType = TutorialRewardType.None,
                rewardAmount = 0,
                rewardLabel = "",
                highlightTarget = TutorialHighlightTarget.StationTab
            },
            new TutorialObjectiveDefinition
            {
                id = "obj_planet_2",
                hudTitle = "Avvia il Varco verso il Pianeta 2",
                terminalHint = "Raggiungi il valore energetico richiesto per attivare il varco spaziotemporale dal menù {icon:planet} per raggiungere Pyros-K4.",
                objectiveType = TutorialObjectiveType.StartPlanetTravelOrReachPlanet,
                targetCount = 1,
                rewardType = TutorialRewardType.None,
                rewardAmount = 0,
                rewardLabel = "",
                highlightTarget = TutorialHighlightTarget.PlanetStatusButton
            }
        };
    }
}
