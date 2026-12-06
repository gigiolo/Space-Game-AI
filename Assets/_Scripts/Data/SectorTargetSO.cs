// --- File: _Scripts\Data\SectorTargetSO.cs ---
using UnityEngine;
using BreakInfinity;

[CreateAssetMenu(fileName = "NewSectorTarget", menuName = "Aetheris/Sector Target")]
public class SectorTargetSO : ScriptableObject
{
    [Header("Identità Settore")]
    public string id;
    public string targetName;
    [TextArea(2, 4)]
    public string description;
    public Sprite icon;

    [Header("Tipologia Corpo Celeste")]
    public SectorCelestialType celestialType = SectorCelestialType.StandardBody;

    public enum OrbitKinematicType
    {
        Auto = 0,                   // Tier 1 = Geocentrico (anello chiuso attorno ad Aurelia), Tier 2+ = Eliocentrico (arco aperto solare), Tier 5 = Oggetto statico
        GeocentricClosedRing = 1,   // Forza anello chiuso attorno al pianeta centrale (es. lune o stazioni)
        HeliocentricOpenArc = 2,    // Forza arco aperto eliocentrico indipendente (es. pianeti indipendenti)
        StationarySpaceObject = 3   // Oggetto fermo nello spazio senza orbita che ruota sul proprio asse (Tier 5)
    }

    public enum HeliocentricOrbitRelation
    {
        Auto = 0,       // Alternanza automatica: crea sia orbite interne che esterne nei Tier 2+
        Internal = 1,   // Orbita interna rispetto al pianeta del giocatore (più vicina alla Stella)
        External = 2    // Orbita esterna rispetto al pianeta del giocatore (più lontana dalla Stella)
    }

    [Tooltip("Cinematica orbitale: Auto (Tier 1 chiuso, Tier 2-4 arco aperto, Tier 5 fermo), GeocentricClosedRing, HeliocentricOpenArc, StationarySpaceObject.")]
    public OrbitKinematicType kinematicType = OrbitKinematicType.Auto;

    [Header("Cinematica Eliocentrica (Tier 2+)")]
    [Tooltip("Specifica se l'orbita eliocentrica è interna (più vicina al Sole rispetto al giocatore) o esterna (oltre il pianeta del giocatore). Auto crea una distribuzione equilibrata.")]
    public HeliocentricOrbitRelation heliocentricOrbitRelation = HeliocentricOrbitRelation.Auto;

    [Tooltip("Scorciatoia rapida: spunta per forzare quest'orbita ad essere esterna al pianeta del giocatore.")]
    public bool isExternalOrbit = false;

    [Header("Rotazione Assiale Spaziale (Tier 5 & Oggetti Statici)")]
    [Tooltip("Se true, il corpo celeste compie una rotazione continua sul proprio asse nello spazio.")]
    public bool enableSelfRotation = false;

    [Tooltip("Velocità di rotazione sul proprio asse in gradi al secondo.")]
    public float selfRotationSpeed = 25f;

    [Header("Coordinate e Posizionamento")]
    public int associatedPlanetIndex;
    [Tooltip("1 = Locale, 2 = Esterno, 3 = Profondo, 4 = Interstellare, 5 = Spazio Profondo")]
    public int tierDistanceLevel = 1;
    public float distanceLightYears;
    [Range(0f, 360f)]
    public float orbitAngleDegrees; // Angolo da 0 a 360 per la disposizione polare nel radar

    [Header("Parametri 3D Olografici (Override Opzionale)")]
    [Tooltip("Se true, traccia un'orbita ellittica 3D chiusa attorno al centro (abilitata di default per i primi 3-4 tier).")]
    public bool hasEllipticalOrbit = true;
    [Tooltip("Semi-asse maggiore manuale in unità 3D (0 = calcolato deterministicamente da distanceLightYears/tier).")]
    public float overrideSemiMajorAxis = 0f;
    [Tooltip("Eccentricità dell'ellisse tra 0 (circolare) e 0.85 (allungata). Valori negativi = calcolo automatico deterministico.")]
    public float overrideEccentricity = -1f;
    [Tooltip("Inclinazione orbitale 3D in gradi (tilt dell'ellisse). Valori < -360 = calcolo automatico deterministico.")]
    public float overrideInclinationDegrees = -999f;
    [Tooltip("Colore neon personalizzato per la sfera del corpo celeste, il mirino e la sua orbita 3D. Se impostato con alpha > 0, sovrascrive individualmente il colore di questa destinazione.")]
    public Color customOrbitColor = Color.clear;

    [Header("Costi e Durata")]
    [Tooltip("Costo fisso in Energia come stringa per BigDouble, es: 1000 o 1.5e6")]
    public string fixedEnergyCost = "1000";
    public int durationSeconds = 60;

    [Header("Progressione Scansione")]
    [Tooltip("Numero totale di spedizioni necessarie per raggiungere il 100%")]
    public int requiredScans = 1;

    [Header("Slot Dati per Spedizione (Range Min-Max)")]
    [Tooltip("Minimo numero di pacchetti dati complessivi estratti da questo viaggio.")]
    public int minDataDrops = 1;
    [Tooltip("Massimo numero di pacchetti dati complessivi estratti da questo viaggio.")]
    public int maxDataDrops = 2;

    [System.Serializable]
    public class SectorTheoryPoolItem
    {
        public PhysicalTheorySO theory;
        [Tooltip("Peso relativo nell'estrazione (es. 70 Base, 25 Avanzata, 5 Rara).")]
        public int dropWeight = 50;
    }

    [Header("Pool Teorie Disponibili")]
    [Tooltip("Elenco delle teorie con pesi relativi assegnabili per ciascun pacchetto dati estratto.")]
    public System.Collections.Generic.List<SectorTheoryPoolItem> theoryPool = new System.Collections.Generic.List<SectorTheoryPoolItem>();

    [SerializeField, HideInInspector] private PhysicalTheorySO exclusiveTheoryReward;
    [System.Serializable]
    public class LegacyTheoryDropRate { public PhysicalTheorySO theory; public float dropChance; }
    [SerializeField, HideInInspector] private System.Collections.Generic.List<LegacyTheoryDropRate> potentialTheories;

    private void OnEnable()
    {
        if (theoryPool == null || theoryPool.Count == 0)
        {
            theoryPool = new System.Collections.Generic.List<SectorTheoryPoolItem>();

            if (potentialTheories != null && potentialTheories.Count > 0)
            {
                foreach (var pt in potentialTheories)
                {
                    if (pt != null && pt.theory != null)
                    {
                        theoryPool.Add(new SectorTheoryPoolItem
                        {
                            theory = pt.theory,
                            dropWeight = Mathf.RoundToInt(pt.dropChance > 0 ? pt.dropChance : 50)
                        });
                    }
                }
            }
            else if (exclusiveTheoryReward != null)
            {
                theoryPool.Add(new SectorTheoryPoolItem
                {
                    theory = exclusiveTheoryReward,
                    dropWeight = 100
                });
            }
        }
    }

    [Header("Ricompense Iridio")]
    public int minIridiumPerScan;
    public int maxIridiumPerScan;
    [Tooltip("Rendita oraria passiva una volta completato il settore")]
    public int passiveIridiumPerHour;

    [Header("Ricompense Energia (Disabilitato)")]
    [Tooltip("L'invio delle sonde non eroga mai energia.")]
    [HideInInspector] public string minEnergyPerScan = "0";
    [HideInInspector] public string maxEnergyPerScan = "0";

    [Header("Ricompensa Capitolo Storia (Opzionale)")]
    [Tooltip("Capitolo di storia sbloccato al completamento del settore (100%)")]
    public StoryChapterSO unlockedStoryChapter;

    [Header("Colonizzazione & Avamposto")]
    [Tooltip("Numero totale di sonde di colonizzazione necessarie per trasformare il settore in Avamposto")]
    public int requiredColonizationProbes = 3;

    [Tooltip("Costo fisso in Energia per singola sonda di colonizzazione (stringa BigDouble)")]
    public string colonizationEnergyCost = "5000";

    [Tooltip("Costo in Iridio per singola sonda di colonizzazione")]
    public int colonizationIridiumCost = 10;

    [Tooltip("Produzione energetica locale generata dall'avamposto al secondo una volta colonizzato (stringa BigDouble)")]
    public string localEnergyPerSec = "50";

    [Tooltip("Raggio di copertura in Anni Luce per cui un avamposto su questo settore può raggiungere bersagli adiacenti")]
    public float autonomousOutpostRangeLightYears = 0.5f;

    [Header("Parametri Spedizione Iridio Colonia")]
    [Tooltip("Intervallo di tempo (in minuti) tra ogni spedizione automatica di Iridio alla stazione")]
    public float colonyShipmentIntervalMinutes = 10f;

    [Tooltip("Quantità fissa di Iridio consegnata per singola spedizione")]
    public int colonyShipmentIridiumAmount = 5;

    public float GetColonyShipmentIntervalMinutes()
    {
        if (colonyShipmentIntervalMinutes > 0f) return colonyShipmentIntervalMinutes;
        return 10f;
    }

    public int GetColonyShipmentIridiumAmount()
    {
        if (colonyShipmentIridiumAmount > 0) return colonyShipmentIridiumAmount;
        if (passiveIridiumPerHour > 0)
        {
            float hours = GetColonyShipmentIntervalMinutes() / 60f;
            return Mathf.Max(1, Mathf.RoundToInt(passiveIridiumPerHour * hours));
        }
        return Mathf.Max(2, tierDistanceLevel * 2);
    }

    public int GetEffectiveRequiredColonizationProbes()
    {
        if (requiredColonizationProbes > 0) return requiredColonizationProbes;
        switch (celestialType)
        {
            case SectorCelestialType.GasGiant: return 6;
            case SectorCelestialType.RemoteStar: return 25;
            case SectorCelestialType.Singularity: return 15;
            default:
                return tierDistanceLevel <= 1 ? 2 : (tierDistanceLevel == 2 ? 3 : 5);
        }
    }

    public BigDouble GetColonizationEnergyCost()
    {
        BigDouble result;
        if (!string.IsNullOrEmpty(colonizationEnergyCost) && BigDouble.TryParse(colonizationEnergyCost, out BigDouble cost))
        {
            result = cost > 0 ? cost : (BigDouble.TryParse(fixedEnergyCost, out BigDouble scanCost) ? scanCost * 2 : 2000);
        }
        else if (BigDouble.TryParse(fixedEnergyCost, out BigDouble scanCost))
        {
            result = scanCost * 2;
        }
        else
        {
            result = 2000;
        }

        if (GameManager.Instance != null && GameManager.Instance.globalProbeCostMultiplier > 0)
        {
            result *= GameManager.Instance.globalProbeCostMultiplier;
        }
        return result;
    }

    public int GetColonizationIridiumCost()
    {
        if (colonizationIridiumCost > 0) return colonizationIridiumCost;
        return Mathf.Max(5, tierDistanceLevel * 5);
    }

    public BigDouble GetLocalEnergyPerSec()
    {
        if (!string.IsNullOrEmpty(localEnergyPerSec) && BigDouble.TryParse(localEnergyPerSec, out BigDouble rate))
        {
            if (rate > 0) return rate;
        }
        if (!string.IsNullOrEmpty(fixedEnergyCost) && BigDouble.TryParse(fixedEnergyCost, out BigDouble scanCost) && scanCost > 0)
        {
            BigDouble fallback = scanCost * 0.01;
            BigDouble minFloor = 10 * tierDistanceLevel;
            return fallback > minFloor ? fallback : minFloor;
        }
        return 10 * tierDistanceLevel;
    }

    public float GetAutonomousOutpostRange()
    {
        if (autonomousOutpostRangeLightYears > 0f) return autonomousOutpostRangeLightYears;
        return 0.35f * tierDistanceLevel;
    }

    [Header("Parametri Singolarità (Dilatazione Temporale)")]
    [Tooltip("Ore simulate di produzione economica compresse nella Crono-Capsula al rientro")]
    public float timeDilationSimulatedHours = 4.0f;

    [Header("Parametri Stella Remota (Sfera di Dyson & Wormhole)")]
    [Tooltip("Se true, al completamento della Sfera di Dyson (100%) questo settore apre un Wormhole verso le fasce remote")]
    public bool opensWormholeOnDysonCompletion = true;

    public float GetTimeDilationSimulatedHours()
    {
        if (timeDilationSimulatedHours > 0f) return timeDilationSimulatedHours;
        return 2.0f * Mathf.Max(1, tierDistanceLevel);
    }
}

