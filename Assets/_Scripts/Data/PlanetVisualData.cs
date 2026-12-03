using UnityEngine;

public enum PlanetType
{
    Terrestrial,
    GasGiant
}

public enum OrbitalStationMode
{
    ConcentricRing,    // Standard: l'anello abbraccia l'equatore del pianeta (Terra, Marte)
    DetachedSatellite  // Giganti: la stazione orbita a quota fissa come satellite autonomo con doppia visuale (Giove)
}

[CreateAssetMenu(fileName = "Visual_NewPlanet", menuName = "Aetheris/Planet Visual Data")]
public class PlanetVisualData : ScriptableObject
{
    [Header("Classificazione & Popolazione")]
    [Tooltip("Terrestrial: colonizzazione della superficie differenziata per biomi; GasGiant: rete orbitale sopra l'atmosfera.")]
    public PlanetType planetType = PlanetType.Terrestrial;

    [Tooltip("Quota orbitale (moltiplicatore del raggio) su cui disporre la rete di emitter per i pianeti gassosi (es. 1.25 - 1.45).")]
    [Range(1.1f, 2.0f)]
    public float orbitalAltitudeMultiplier = 1.30f;

    [Header("Configurazione Stazione Orbitale")]
    [Tooltip("ConcentricRing: anello equatoriale aderente (default); DetachedSatellite: stazione satellite a quota fissa.")]
    public OrbitalStationMode stationMode = OrbitalStationMode.ConcentricRing;

    [Tooltip("Distanza orbitale dal centro del pianeta in modalità DetachedSatellite. Se <= 0, calcolata come (radius + 3.5f).")]
    public float detachedOrbitDistance = 5.5f;

    [Tooltip("Velocità di rivoluzione orbitale attorno al pianeta gigante (gradi/sec).")]
    public float detachedOrbitSpeed = 3.5f;

    [Tooltip("Inclinazione dell'asse orbitale attorno al gigante.")]
    public Vector3 detachedOrbitAxis = Vector3.up;

    [Header("Maschera Biomi (Pianeti Terrestri)")]
    [Tooltip("Texture in scala di grigi: Bianco (>= LandThreshold) = Terraferma (Città + Emitter + Connessioni); Grigio (>= OceanThreshold) = Oceano (Solo Emitter + Connessioni, NESSUNA decal città al suolo); Nero (< OceanThreshold) = Zona inibita/Lava (Nessun emitter). Se vuoto, l'intero pianeta è considerato terraferma.")]
    public Texture2D biomeMask;

    [Tooltip("Soglia di grigio minima per essere considerato Terraferma. Default: 0.55")]
    [Range(0.0f, 1.0f)]
    public float landThreshold = 0.55f;

    [Tooltip("Soglia di grigio minima per essere considerato Oceano/Piattaforma acquatica. Sotto questo valore lo spawn è vietato. Default: 0.20")]
    [Range(0.0f, 1.0f)]
    public float oceanThreshold = 0.20f;

    [Tooltip("Margine radiale di sicurezza dalla costa per la decal urbana (0 = nessun controllo, 0.85 = l'intero raggio della decal deve stare su terraferma per non sbordare in mare).")]
    [Range(0.0f, 1.0f)]
    public float cityCoastlineSafetyMargin = 0.85f;

    [Tooltip("Se VERO, se lo spazio su terraferma vicino alla riva è limitato, ridimensiona la decal urbana invece di sopprimerla del tutto.")]
    public bool adaptCitySizeNearCoast = true;

    [Header("Geometria")]
    [Range(2, 6)] public int resolution = 4; // 4 è ottimo per mobile
    public float radius = 1.6f; // Combacia con il tuo default attuale

    [Header("Superficie")]
    public Texture2D albedoMap;
    public Texture2D normalMap;
    public Texture2D emissionMap; // Per le luci città statiche (opzionale)
    public Color tintColor = Color.white;

    [Header("Riflesso Speculare (Specular Glint)")]
    [Tooltip("Abilita il riflesso speculare del sole su oceani, mari e calotte di ghiaccio.")]
    public bool hasSpecularGlint = true;
    [Tooltip("Maschera speculare dedicata (scala di grigi: bianco = riflettente, nero = terra opaca). Se vuota, usa la BiomeMask (se presente) o auto-rilevamento per pianeti acquatici/ghiacciati.")]
    public Texture2D specularMask;
    [Range(0.0f, 4.0f), Tooltip("Brillantezza del riflesso speculare solare (0 = spento, 1.8 = brillante e fotorealistico)")]
    public float specularIntensity = 1.8f;
    [Range(0.1f, 0.99f), Tooltip("Levigatezza superficiale (0.80 = ghiaccio ruvido diffuso, 0.94 = mare calmo compatto e brillante)")]
    public float specularSmoothness = 0.93f;
    [Tooltip("Tinta colore del riflesso speculare (di solito bianco caldo o intonata alla stella)")]
    public Color specularColor = new Color(1.0f, 0.98f, 0.95f, 1.0f);

    [Header("Atmosfera")]
    public bool hasAtmosphere = true;
    [Tooltip("Colore principale dell'atmosfera diurna")]
    public Color atmosphereColor = new Color(0.35f, 0.65f, 1f, 0.95f);
    [Tooltip("Colore del tramonto / terminatore lungo l'orizzonte")]
    public Color sunsetColor = new Color(1.0f, 0.45f, 0.2f, 1.0f);
    [Tooltip("Scala relativa al raggio (1.0 = superficie). Consigliato: 1.025 - 1.04")]
    public float atmosphereHeight = 1.028f;
    [Tooltip("Curvatura Fresnel dell'alone atmosferico")]
    public float fresnelPower = 3.5f;
    [Range(0.0f, 1.0f), Tooltip("Intensità della foschia atmosferica sul bordo del pianeta (0 = nessuna, 0.65 = realistica)")]
    public float surfaceHazeIntensity = 0.65f;
    [Range(1.0f, 8.0f), Tooltip("Curvatura Fresnel della foschia sul bordo della superficie")]
    public float surfaceHazePower = 2.8f;

    [Header("Nuvole")]
    public bool hasClouds = false;
    public Texture2D cloudTexture; // Texture bianca con sfondo trasparente
    public Color cloudColor = new Color(0.85f, 0.88f, 0.92f, 0.70f); // Tinta morbida non accecante
    [Range(0.0f, 1.0f), Tooltip("Copertura nuvolosa (0.2 = rare e sottili, 0.5 = moderate, 0.8 = dense)")]
    public float cloudDensity = 0.5f;
    [Tooltip("Scala relativa al raggio (1.0 = superficie). Consigliato: 1.006 - 1.015")]
    public float cloudHeight = 1.008f; 
    [Tooltip("Velocità di rotazione in gradi al secondo (Usa valori negativi per contro-ruotare)")]
    public float cloudRotationSpeed = -5f; 
    [Range(0.0f, 1.0f), Tooltip("Intensità dell'ombra proiettata dalle nuvole sul terreno (0 = disattivata, 0.45 = realistica, 0.7 = marcata)")]
    public float cloudShadowIntensity = 0.45f;
    [Range(0.0f, 0.05f), Tooltip("Distanza di proiezione dell'ombra delle nuvole rispetto all'inclinazione del sole")]
    public float cloudShadowOffset = 0.012f;

    [Header("Sfondo Stellare / Universo (Wormhole)")]
    [Tooltip("Texture equirettangolare opzionale per lo sfondo stellare di questo pianeta (se nulla, selezione deterministica tra le skybox del progetto).")]
    public Texture2D skyboxTexture;
    [Tooltip("Tinta colore opzionale per la volta celeste di questo pianeta.")]
    public Color skyTint = Color.white;
    [Tooltip("Rotazione Eulero opzionale della sfera celeste per differenziare le costellazioni tra universi.")]
    public Vector3 skyRotationEuler = Vector3.zero;

    public Color GetEffectiveSkyTint()
    {
        if (skyTint.a <= 0.01f || skyTint.maxColorComponent <= 0.01f)
        {
            return Color.white;
        }
        return skyTint;
    }

    [Header("Capacità Planetaria")]
    [Tooltip("Capacità teorica di riferimento per un pianeta standard (raggio 1.0, 100% terraferma).")]
    public int baseCapacityReference = 1000;

    /// <summary>
    /// Calcola la capienza massima automatica di emitter basata su:
    /// 1. Raggio effettivo (superficie della sfera ~ R^2, inclusa quota orbitale per pianeti gassosi)
    /// 2. Maschera biomi (integrazione sferica corretta: terraferma 100%, oceano 60%, inibito/vuoto 0%)
    /// </summary>
    public int CalculateAutomaticCapacity()
    {
        float effRadius = (planetType == PlanetType.GasGiant) 
            ? radius * (orbitalAltitudeMultiplier > 0 ? orbitalAltitudeMultiplier : 1.30f)
            : radius;

        if (effRadius <= 0f) effRadius = 1.0f;

        float surfaceAreaFactor = (effRadius * effRadius) / (1.0f * 1.0f);
        float usableFraction = 1.0f;

        if (planetType == PlanetType.Terrestrial && biomeMask != null)
        {
            try
            {
                int width, height;
                Color[] pixels = PlanetPopulationVisuals.ExtractPixelsSafely(biomeMask, out width, out height);
                if (pixels != null && width > 0 && height > 0)
                {
                    float totalWeight = 0f;
                    float usableWeight = 0f;

                    for (int y = 0; y < height; y++)
                    {
                        // Integrazione sferica per proiezione equirettangolare
                        float lat = ((y + 0.5f) / height) * Mathf.PI;
                        float rowWeight = Mathf.Sin(lat);

                        int rowOffset = y * width;
                        for (int x = 0; x < width; x++)
                        {
                            float lum = pixels[rowOffset + x].r;
                            totalWeight += rowWeight;

                            if (lum >= landThreshold)
                            {
                                usableWeight += rowWeight * 1.0f;
                            }
                            else if (lum >= oceanThreshold)
                            {
                                usableWeight += rowWeight * 0.60f;
                            }
                            // lum < oceanThreshold è zona inibita/ostile (peso 0)
                        }
                    }

                    if (totalWeight > 0f)
                    {
                        usableFraction = usableWeight / totalWeight;
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[PlanetVisualData] Errore nel calcolo capacità per {name}: {ex.Message}");
                usableFraction = 1.0f;
            }
        }

        float rawCap = baseCapacityReference * surfaceAreaFactor * usableFraction;
        int roundedCap = Mathf.RoundToInt(rawCap / 50f) * 50;
        return Mathf.Max(50, roundedCap);
    }
}