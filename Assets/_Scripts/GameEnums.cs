using UnityEngine;

// Definisce come scala il costo
public enum CostCurve
{
    Linear,
    Exponential,
    Fixed
}

// Definisce il tipo di risorsa
public enum CurrencyType
{
    Energy,
    ScientificNodes,
    ExoticMatter
}

public enum ResearchType
{
    Additive,
    Multiplier
}

public enum ResearchTarget
{
    GlobalProduction,
    ClickPower,
    EmitterMaxCap,
    LogisticsCapacity,
    EmitterProductionSpeed,
    ClickProductionPercent, // Aggiunto per futuri usi
    StorageCapacity,        // <--- AGGIUNTO (Fix Errore CS0117)
    CoolingCapacity,        // Dissipazione termica / Radiatori
    ProductionAndLogistics  // Ricerche ibride (Produzione Globale + Capacità Logistica)
}

public enum DroneMissionType
{
    Exploration,
    Colonization,
    Research
}

public enum SectorCelestialType
{
    StandardBody,    // Asteroide, Luna, Pianeta roccioso
    GasGiant,        // Gigante gassoso
    RemoteStar,      // Stella remota (Sfera di Dyson & Wormhole)
    Singularity      // Buco nero / Pozzo gravitazionale (Dilatazione temporale)
}
