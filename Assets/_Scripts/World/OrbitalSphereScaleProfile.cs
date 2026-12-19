// --- File: _Scripts/World/OrbitalSphereScaleProfile.cs ---
using UnityEngine;

/// <summary>
/// Interfaccia comune per le strutture sferiche della stazione spaziale
/// i cui stadi visivi seguono i raggi standard di <see cref="OrbitalSphereScaleProfile"/>.
/// </summary>
public interface IOrbitalSphereStageTarget
{
    string StationPieceId { get; }
    void ApplyStageLevel(int level, bool instant = false);
}

/// <summary>
/// Configurazione centralizzata (Single Source of Truth) per i raggi standard per livello
/// delle strutture sferiche della stazione spaziale:
/// - Supercondensatore Orbitante (mod_condenser)
/// - Magazzino Iridio Orbitale (mod_vault)
/// - Sfera Dati Fisici / Astrolabio 3D (mod_astrolabe)
/// </summary>
[CreateAssetMenu(fileName = "OrbitalSphereScaleProfile", menuName = "Space Game/Orbital Sphere Scale Profile")]
public class OrbitalSphereScaleProfile : ScriptableObject
{
    public const string ResourcesPath = "OrbitalSphereScaleProfile";

    private static OrbitalSphereScaleProfile _cachedResourcesAsset;
    private static OrbitalSphereScaleProfile _runtimeFallback;
    private static OrbitalSphereScaleProfile _activeOverride;

    public static OrbitalSphereScaleProfile Instance
    {
        get
        {
            if (_activeOverride != null) return _activeOverride;

            if (OrbitalStationManager.ActiveInstance != null &&
                OrbitalStationManager.ActiveInstance.SphereScaleProfile != null)
            {
                return OrbitalStationManager.ActiveInstance.SphereScaleProfile;
            }

            if (_cachedResourcesAsset == null)
            {
                _cachedResourcesAsset = Resources.Load<OrbitalSphereScaleProfile>(ResourcesPath);
            }
            if (_cachedResourcesAsset != null) return _cachedResourcesAsset;

            if (_runtimeFallback == null)
            {
                _runtimeFallback = CreateInstance<OrbitalSphereScaleProfile>();
                _runtimeFallback.name = "OrbitalSphereScaleProfile (Runtime Default)";
                _runtimeFallback.hideFlags = HideFlags.DontSave;
            }
            return _runtimeFallback;
        }
    }

    public static void SetActiveOverride(OrbitalSphereScaleProfile profile)
    {
        _activeOverride = profile;
    }

    [Header("Raggi Standard Condivisi (Livello 1..N)")]
    [Tooltip("Raggio world standard comune al Livello 1 per tutte e tre le sfere.")]
    [Min(0.05f)]
    public float baseRadiusLevel1 = 0.20f;

    [Tooltip("Incremento percentuale per ciascun livello successivo rispetto al precedente (0.30 = +30%).")]
    [Range(0f, 1.5f)]
    public float radiusGrowthPercentPerLevel = 0.30f;

    [Tooltip("Durata in secondi della crescita fluida della sfera al completamento di un upgrade.")]
    [Min(0.05f)]
    public float growthTransitionDuration = 0.75f;

    [Header("Supercondensatore — Densità Geodetica")]
    [Tooltip("Frequenza geodetica al Livello 1 (es. 5 = 252 celle tra esagoni e pentagoni).")]
    [Range(2, 12)]
    public int condenserBaseGeodesicFrequency = 5;

    [Tooltip("Frequenza geodetica massima per i livelli avanzati.")]
    [Range(4, 24)]
    public int condenserMaxGeodesicFrequency = 16;

    [Header("Magazzino Iridio — Densità Tessere")]
    [Tooltip("Suddivisioni della sfera a tessere al Livello 1 (es. 6 = 12 paralleli x 24 settori).")]
    [Range(2, 12)]
    public int vaultBaseTileSubdivisions = 6;

    [Tooltip("Suddivisioni massime per i livelli avanzati.")]
    [Range(4, 32)]
    public int vaultMaxTileSubdivisions = 22;

    [Header("Astrolabio — Dimensioni Fisse di Livello 1")]
    [Tooltip("Raggio della sfera centrale con circuiti (costante per tutti i livelli).")]
    [Min(0.02f)]
    public float astrolabeCoreRadius = 0.08f;

    [Tooltip("Spessore radiale di ogni anello orbitale (costante per tutti i livelli).")]
    [Min(0.002f)]
    public float astrolabeRingRadialThickness = 0.011f;

    [Tooltip("Altezza assiale di ogni anello orbitale (costante per tutti i livelli).")]
    [Min(0.002f)]
    public float astrolabeRingAxialHeight = 0.015f;

    [Tooltip("Raggio delle gemme di livello incastonate sugli anelli (costante per tutti i livelli).")]
    [Min(0.002f)]
    public float astrolabeLevelNodeRadius = 0.012f;

    [Tooltip("Altezza delle gemme di livello incastonate sugli anelli (costante per tutti i livelli).")]
    [Min(0.002f)]
    public float astrolabeLevelNodeHeight = 0.024f;

    [Tooltip("Distanza tra la linea centrale dell'anello i e il raggio standard R(i) del guscio Fresnel.")]
    [Min(0.005f)]
    public float astrolabeOuterShellMargin = 0.025f;

    /// <summary>
    /// Fattore moltiplicativo del raggio per il livello indicato (Livello 1 => 1.0).
    /// </summary>
    public float GetScaleFactorForLevel(int level)
    {
        int clampedLevel = Mathf.Max(1, level);
        float growth = Mathf.Max(0f, radiusGrowthPercentPerLevel);
        return Mathf.Pow(1f + growth, clampedLevel - 1);
    }

    /// <summary>
    /// Raggio world standard condiviso per il livello indicato.
    /// </summary>
    public float GetRadiusForLevel(int level)
    {
        return Mathf.Max(0.05f, baseRadiusLevel1) * GetScaleFactorForLevel(level);
    }

    /// <summary>
    /// Frequenza geodetica per il Supercondensatore al livello indicato,
    /// scalata linearmente col raggio per mantenere costante la dimensione fisica delle celle.
    /// </summary>
    public int GetCondenserGeodesicFrequency(int level)
    {
        int minFreq = Mathf.Max(2, condenserBaseGeodesicFrequency);
        int maxFreq = Mathf.Max(minFreq, condenserMaxGeodesicFrequency);
        int scaled = Mathf.RoundToInt(condenserBaseGeodesicFrequency * GetScaleFactorForLevel(level));
        return Mathf.Clamp(scaled, 2, maxFreq);
    }

    /// <summary>
    /// Suddivisioni delle tessere mobili per il Magazzino Iridio al livello indicato,
    /// scalate linearmente col raggio per mantenere costante la dimensione fisica delle tessere.
    /// </summary>
    public int GetVaultTileSubdivisions(int level)
    {
        int minSub = Mathf.Max(2, vaultBaseTileSubdivisions);
        int maxSub = Mathf.Max(minSub, vaultMaxTileSubdivisions);
        int scaled = Mathf.RoundToInt(vaultBaseTileSubdivisions * GetScaleFactorForLevel(level));
        return Mathf.Clamp(scaled, 2, maxSub);
    }

    /// <summary>
    /// Raggio della linea centrale dell'anello i (0-based), garantendo che anello e gemme
    /// restino interamente dentro R(i + 1) con margine di sicurezza verso il nucleo e il guscio.
    /// </summary>
    public float GetAstrolabeRingRadius(int ringIndexZeroBased)
    {
        int levelNum = Mathf.Max(1, ringIndexZeroBased + 1);
        float outerR = GetRadiusForLevel(levelNum);
        float extentHalf = Mathf.Max(astrolabeRingRadialThickness * 0.5f, astrolabeLevelNodeRadius);

        float minSafeRadius = astrolabeCoreRadius + extentHalf + 0.01f;
        float maxSafeRadius = Mathf.Max(minSafeRadius, outerR - extentHalf - 0.005f);
        float desiredRadius = outerR - astrolabeOuterShellMargin;

        return Mathf.Clamp(desiredRadius, minSafeRadius, maxSafeRadius);
    }
}
