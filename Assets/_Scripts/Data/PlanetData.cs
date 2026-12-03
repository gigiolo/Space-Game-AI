using UnityEngine;
using BreakInfinity;

[CreateAssetMenu(fileName = "NewPlanetData", menuName = "Aetheris/Planet Data")]
public class PlanetData : ScriptableObject
{
    [Header("Planet Info")]
    [Tooltip("The name of the planet.")]
    public string planetName;

    [Tooltip("L'icona da mostrare nella schermata di caricamento.")]
    public Sprite planetIcon;

    [Tooltip("The name of the scene to load for this planet.")]
    public string sceneName;

    [Header("Audio")] // <--- NUOVO
    [Tooltip("La musica di sottofondo per questo pianeta.")]
    public AudioClip planetThemeMusic;

    // --- NUOVA SEZIONE PER GRAFICA PROCEDURALE ---
    [Header("Procedural Generation")]
    [Tooltip("Se assegnato, il pianeta verrà generato via codice usando questi dati visivi.")]
    public PlanetVisualData visualData;
    // ---------------------------------------------

    [Header("Travel Mechanics")]
    [Tooltip("Distanza dal pianeta precedente.")]
    public BigDouble travelDistance;

    [Header("Progression")]
    [Tooltip("The Planet Value required to unlock travel to the next planet.")]
    public BigDouble requiredPlanetValue;

    public BigDouble GetRequiredPlanetValue()
    {
        BigDouble req = requiredPlanetValue;
        if (GameManager.Instance != null && GameManager.Instance.globalPlanetRequirementMultiplier > 0)
        {
            req *= GameManager.Instance.globalPlanetRequirementMultiplier;
        }

        // Sconto asintotico fornito dalle Teorie di Ingegneria Spaziale / Wormhole
        double discountBonus = DroneManager.Instance != null
            ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.SpacecraftAndTravelDiscount)
            : 0.0;
        if (discountBonus > 0.0)
        {
            req = req / (1.0 + discountBonus);
        }

        return req;
    }

    [Header("Economic Balance")]
    [Tooltip("Base multiplier for energy production on this planet.")]
    public BigDouble productionMultiplier = 1;

    [Tooltip("A balancing factor for the Planet Value calculation.")]
    public BigDouble balanceFactor = 1;

    [Header("Planetary Capacity")]
    [Tooltip("Se true, calcola automaticamente la capienza massima del pianeta in base alla superficie, raggio e biomi.")]
    public bool autoCalculateCapacity = true;

    [Tooltip("Capienza massima di emitter costruibili su questo pianeta (se autoCalculateCapacity è attivo, questo valore viene sincronizzato automaticamente).")]
    public int maxPlanetaryCapacity = 1000;

    public int GetEffectiveMaxCapacity()
    {
        if (autoCalculateCapacity && visualData != null)
        {
            return visualData.CalculateAutomaticCapacity();
        }
        return maxPlanetaryCapacity > 0 ? maxPlanetaryCapacity : 1000;
    }

    private void OnValidate()
    {
        if (autoCalculateCapacity && visualData != null)
        {
            maxPlanetaryCapacity = visualData.CalculateAutomaticCapacity();
        }
    }
}