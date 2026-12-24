// --- File: _Scripts\Managers\PlanetManager.cs ---
using UnityEngine;
using System; 
using System.Collections.Generic;
using BreakInfinity;
using UnityEngine.SceneManagement; 

public class PlanetManager : MonoBehaviour
{
    public static PlanetManager Instance { get; private set; }

    public event Action OnTravelStarted;
    public event Action OnPlanetChanged;

    [Header("Planet Configuration")]
    public List<PlanetData> planets;

    [Header("Audio Settings")]
    [Tooltip("Se attivo (default), riproduce la colonna sonora specifica del pianeta assegnata nei dati del pianeta (PlanetData).")]
    [SerializeField] private bool playPlanetThemeMusic = true;
    public bool PlayPlanetThemeMusic => playPlanetThemeMusic;

    public AudioClip GetPlanetThemeMusic(PlanetData data)
    {
        return playPlanetThemeMusic && data != null ? data.planetThemeMusic : null;
    }

    [HideInInspector] public int currentPlanetIndex = 0;

    [HideInInspector] public bool isPreparingForLaunch = false;
    [HideInInspector] public BigDouble launchPreparationProgress = 0;
    [HideInInspector] public BigDouble lockedLaunchRequirement = 0; 

    [HideInInspector] public bool isTraveling = false;
    [HideInInspector] public DateTime travelStartTime;

    [HideInInspector] public double currentLockedDuration = 0f;
    [HideInInspector] public bool pendingLanding = false; 

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        SanitizePlanetList();
    }

    /// <summary>
    /// Rimuove eventuali slot nulli residui dalla lista pianeti e mantiene currentPlanetIndex in un range valido.
    /// </summary>
    public void SanitizePlanetList()
    {
        if (planets == null) return;
        planets.RemoveAll(p => p == null);
        currentPlanetIndex = planets.Count > 0
            ? Mathf.Clamp(currentPlanetIndex, 0, planets.Count - 1)
            : 0;
    }

    private void Start()
    {
        UpdatePlanetMusic();
    }

    public void UpdatePlanetMusic()
    {
        if (!playPlanetThemeMusic)
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.StopMusic();
            }
            return;
        }

        var currentData = GetCurrentPlanetData();
        if (currentData != null && AudioManager.Instance != null && currentData.planetThemeMusic != null)
        {
            AudioManager.Instance.PlayMusic(currentData.planetThemeMusic);
        }
    }

    private void Update()
    {
        // Il salto planetario ora avviene tramite Wormhole diretto senza fasi di preparazione o attesa di crociera.
    }

    public PlanetData GetCurrentPlanetData()
    {
        if (planets == null || planets.Count == 0) return null;
        int idx = Mathf.Clamp(currentPlanetIndex, 0, planets.Count - 1);
        return planets[idx];
    }

    public PlanetData GetNextPlanetData()
    {
        if (planets == null) return null;
        int nextIdx = currentPlanetIndex + 1;
        if (nextIdx >= 0 && nextIdx < planets.Count) return planets[nextIdx];
        return null;
    }

    public double GetTotalTravelDuration() => 0.0;

    /// <summary>
    /// Calcola l'Energy Production Value attuale (indipendente dalla penalità termica).
    /// </summary>
    public BigDouble CalculateEnergyProductionValue() => CalculatePlanetValue();

    public BigDouble CalculatePlanetValue()
    {
        if (GameManager.Instance == null) return 0;
        BigDouble currentEnergyProduction = GameManager.Instance.NominalStableIncomePerSec;
        BigDouble maxEmitters = GameManager.Instance.EmitterCap;
        if (maxEmitters <= 0) maxEmitters = 1;
        BigDouble balanceFactor = GetCurrentPlanetData()?.balanceFactor ?? 1;
        if (balanceFactor <= 0) balanceFactor = 1;

        return currentEnergyProduction * maxEmitters * balanceFactor;
    }

    /// <summary>
    /// Restituisce la percentuale (0.0f a 1.0f) di completamento/colonizzazione del pianeta attuale
    /// basata sull'Energy Production Value raggiunto rispetto a quello richiesto per attivare il Wormhole.
    /// </summary>
    public float GetPlanetColonizationProgress()
    {
        if ((InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit) || isTraveling || pendingLanding) return 1.0f;

        PlanetData currentPlanet = GetCurrentPlanetData();
        if (currentPlanet == null || GetNextPlanetData() == null) return 0f;

        BigDouble req = currentPlanet.GetRequiredPlanetValue();
        if (req <= 0) return 0f;

        BigDouble currentVal = CalculatePlanetValue();
        if (currentVal <= 0) return 0f;

        double ratio = (currentVal / req).ToDouble();
        return Mathf.Clamp01((float)ratio);
    }

    public const int MIN_PLANET_INDEX_FOR_SECTOR_REQUIREMENT = 2; // P3..P6 (indices 2..5)

    public BigDouble GetLaunchEnergyRequirement() => 0;

    /// <summary>
    /// Restituisce il Tier del Settore Sonda richiesto per viaggiare dal pianeta indicato.
    /// P1-P2 (indici 0-1) restano onboarding morbidi senza requisito settore (ritorna 0).
    /// P3-P6 richiedono almeno 1 settore esplorato nel Tier corrispondente (3, 4, 5, 5).
    /// </summary>
    public int GetRequiredSectorTierForPlanet(int planetIndex)
    {
        if (planetIndex < MIN_PLANET_INDEX_FOR_SECTOR_REQUIREMENT) return 0;

        int targetTier = planetIndex + 1;
        int highestTier = DroneManager.Instance != null ? DroneManager.Instance.GetHighestPopulatedTier() : 5;
        if (highestTier <= 0) highestTier = 5;
        return Mathf.Clamp(targetTier, 1, highestTier);
    }

    public int GetRequiredSectorTierForCurrentPlanet()
    {
        return GetRequiredSectorTierForPlanet(currentPlanetIndex);
    }

    public int GetExploredSectorsCountInTier(int tier)
    {
        if (tier <= 0 || DroneManager.Instance == null) return 0;
        return DroneManager.Instance.GetCompletedSectorsCountInTier(tier);
    }

    public bool IsPlanetValueRequirementMet()
    {
        PlanetData currentPlanet = GetCurrentPlanetData();
        PlanetData nextPlanet = GetNextPlanetData();
        if (currentPlanet == null || nextPlanet == null) return false;

        BigDouble req = currentPlanet.GetRequiredPlanetValue();
        return req > 0 && CalculatePlanetValue() >= req;
    }

    public bool IsSectorRequirementMet()
    {
        int requiredTier = GetRequiredSectorTierForCurrentPlanet();
        if (requiredTier <= 0) return true;
        return GetExploredSectorsCountInTier(requiredTier) >= 1;
    }

    /// <summary>
    /// Sul primo pianeta (indice 0), il primo viaggio spaziale richiede che sia stato costruito
    /// almeno il 1° segmento dell'Anello Orbitale ('orbital_ring' >= 1).
    /// </summary>
    public bool IsStationLaunchPrerequisiteMet()
    {
        if (currentPlanetIndex > 0) return true;
        var stationMgr = OrbitalStationManager.ActiveInstance;
        if (stationMgr == null) return true;
        return stationMgr.GetPieceLevel("orbital_ring") >= 1;
    }

    public bool IsPreparationComplete()
    {
        if (isTraveling || (InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit)) return false;
        return IsPlanetValueRequirementMet() && IsSectorRequirementMet() && IsStationLaunchPrerequisiteMet();
    }

    /// <summary>
    /// Raggiunto solo alla fine del sesto/ultimo pianeta (Endgame): richiede di trovarsi
    /// sull'ultimo pianeta configurato, averne soddisfatto la soglia Planet Value e il requisito settore.
    /// Usato per abilitare il Reset Quantistico esclusivamente nel post-endgame.
    /// </summary>
    public bool IsEndgameReached()
    {
        if (planets == null || planets.Count == 0) return false;
        if (currentPlanetIndex < planets.Count - 1) return false;

        PlanetData lastPlanet = GetCurrentPlanetData();
        if (lastPlanet == null) return false;

        BigDouble req = lastPlanet.GetRequiredPlanetValue();
        bool valueMet = req > 0 && CalculatePlanetValue() >= req;
        return valueMet && IsSectorRequirementMet();
    }

    public void StartLaunchPreparation()
    {
        // Obsoleto: l'attivazione del Wormhole è diretta una volta raggiunto Energy Production Value.
    }

    private bool _isTravelLaunchTransitioning = false;

    /// <summary>
    /// Determina se il giocatore si trova attualmente nella visuale della Mappa Olografica 3D (a schermo intero o in transizione).
    /// </summary>
    public bool IsPlayerInHoloMap()
    {
        if (PlanetOrbitCamera.Instance != null && (PlanetOrbitCamera.Instance.IsInHoloMapMode || PlanetOrbitCamera.Instance.IsTransitioningHoloMap))
        {
            return true;
        }
        if (HolographicMap3DController.Instance != null && (HolographicMap3DController.Instance.IsFullscreen || HolographicMap3DController.Instance.IsReturningToPlanet))
        {
            return true;
        }
        return false;
    }

    public void StartInterplanetaryTravel()
    {
        if (isTraveling || _isTravelLaunchTransitioning) return;
        if (!IsPreparationComplete()) return;

        if (InterplanetaryTransitManager.Instance != null)
        {
            InterplanetaryTransitManager.Instance.RequestTransitLaunch();
            return;
        }

        // Fallback diretto nel caso raro in cui InterplanetaryTransitManager non sia presente
        if (IsPlayerInHoloMap())
        {
            _isTravelLaunchTransitioning = true;
            ReturnToPlanetBeforeTravel(() =>
            {
                _isTravelLaunchTransitioning = false;
                CompleteTravel();
            });
            return;
        }

        CompleteTravel();
    }

    private void ReturnToPlanetBeforeTravel(Action onComplete)
    {
        PlanetOrbitCamera.IsInputBlocked = true;

        if (UIManager.Instance != null)
        {
            UIManager.Instance.CloseAllMenusExcept(null);
            if (UIManager.Instance.planetTravelPanel != null)
            {
                UIManager.Instance.planetTravelPanel.SetActive(false);
            }
        }

        PlanetStatusPopup planetPopup = FindFirstObjectByType<PlanetStatusPopup>(FindObjectsInactive.Include);
        if (planetPopup != null)
        {
            planetPopup.ClosePopup();
            if (planetPopup.contentPanel != null)
            {
                planetPopup.contentPanel.SetActive(false);
            }
        }

        SectorDetailPopup sectorPopup = FindFirstObjectByType<SectorDetailPopup>(FindObjectsInactive.Include);
        if (sectorPopup != null && sectorPopup.gameObject.activeInHierarchy)
        {
            sectorPopup.Close(false);
        }

        if (PlanetOrbitCamera.Instance != null && (PlanetOrbitCamera.Instance.IsInHoloMapMode || PlanetOrbitCamera.Instance.IsTransitioningHoloMap))
        {
            PlanetOrbitCamera.Instance.StartTransitionFromHoloMap(restoreMainHUD: false, onComplete: () =>
            {
                onComplete?.Invoke();
            });
        }
        else if (HolographicMap3DController.Instance != null && HolographicMap3DController.Instance.IsFullscreen)
        {
            HolographicMap3DController.Instance.ReturnToPlanet(restoreMainHUD: false, onComplete: () =>
            {
                onComplete?.Invoke();
            });
        }
        else
        {
            onComplete?.Invoke();
        }
    }

    private void ExecuteActualTravelLaunch()
    {
        if (InterplanetaryTransitManager.Instance != null && !InterplanetaryTransitManager.Instance.InTransit)
        {
            InterplanetaryTransitManager.Instance.ProceedWithTransitLaunch();
            return;
        }

        CompleteTravel();
    }

    public void NotifyTravelStarted()
    {
        OnTravelStarted?.Invoke();
    }

    public void CompleteTravel()
    {
        if (InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit)
        {
            InterplanetaryTransitManager.Instance.CompleteTransit();
            return;
        }

        isTraveling = false;
        currentLockedDuration = 0; 
        isPreparingForLaunch = false;
        launchPreparationProgress = 0;
        lockedLaunchRequirement = 0;
        currentPlanetIndex++;

        if (planets == null || currentPlanetIndex >= planets.Count)
        {
            currentPlanetIndex = (planets != null && planets.Count > 0) ? planets.Count - 1 : 0;
            UpdatePlanetMusic();
            pendingLanding = false;
            OnPlanetChanged?.Invoke();
            return;
        }

        UpdatePlanetMusic();
        pendingLanding = false;

        PlanetData nextPlanet = GetCurrentPlanetData();

        GameManager.Instance.PerformPlanetChangeReset();
        GameManager.Instance.OverrideEmitterCount(GameManager.GetInitialEmitterCountForPlanet(currentPlanetIndex));

        PlanetGenerator generator = FindFirstObjectByType<PlanetGenerator>(FindObjectsInactive.Include);
        if (generator != null && nextPlanet != null && nextPlanet.visualData != null)
        {
            generator.Generate(nextPlanet.visualData);
        }

        if (GameManager.Instance.planetVisuals != null) GameManager.Instance.planetVisuals.ResetVisuals();

        if (InterplanetaryTransitManager.Instance != null)
        {
            InterplanetaryTransitManager.Instance.SyncCurrentPlanetVisualsInScene();
        }
        InterplanetaryTransitManager.SyncBuiltStationVisuals();

        if (StationBonuses.Instance != null)
        {
            StationBonuses.Instance.ApplyAllBonuses();
        }
        if (DroneManager.Instance != null)
        {
            DroneManager.Instance.SyncMaxActiveTheories();
        }

        OnPlanetChanged?.Invoke();

        GameManager.Instance.ForceUIUpdate();
        GameManager.Instance.SaveGame();
    }

    public void NotifyPlanetChanged()
    {
        OnPlanetChanged?.Invoke();
    }
}