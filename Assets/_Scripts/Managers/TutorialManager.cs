// --- File: _Scripts\Managers\TutorialManager.cs ---
using System;
using System.Collections;
using System.Collections.Generic;
using BreakInfinity;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public enum FTUEStep
{
    NotStarted,
    TapEnergy,
    OpenResearch,
    BuyFirstUpgrade,
    CloseResearch,
    HoldOverdrive,
    ExplainLogistics,
    Completed
}

public enum TutorialContext
{
    FirstAsteroid,
    FirstHangar,
    FirstBottleneck,
    FirstPlanet,
    FirstSpaceship,
    FirstTheory,
    FirstInfoButton
}

public class TutorialManager : MonoBehaviour
{
    public static TutorialManager Instance { get; private set; }

    [Header("--- 1. CANVAS GROUPS (Per Dissolvenze) ---")]
    public CanvasGroup energyButtonCanvasGroup;
    public CanvasGroup topHudCanvasGroup;
    public CanvasGroup researchButtonCanvasGroup;
    public CanvasGroup planetStatusCanvasGroup;
    [FormerlySerializedAs("spaceshipButtonCanvasGroup")]
    public CanvasGroup artifactsButtonCanvasGroup;
    public CanvasGroup hangarButtonCanvasGroup;
    public CanvasGroup shopButtonCanvasGroup;
    public CanvasGroup optionsButtonCanvasGroup;

    [Header("--- 2. PULSE EFFECTS ---")]
    public AttentionPulseEffect energyPulseEffect;
    public AttentionPulseEffect researchPulseEffect;
    public AttentionPulseEffect planetPulseEffect;
    [FormerlySerializedAs("spaceshipPulseEffect")]
    public AttentionPulseEffect artifactsPulseEffect;
    public AttentionPulseEffect hangarPulseEffect;

    [Header("--- 3. BOTTONI (Per rilevare il click) ---")]
    public Button researchMenuButton;
    public Button planetStatusButton;
    [FormerlySerializedAs("spaceshipButton")]
    public Button artifactsButton;
    public Button hangarButton;

    [Header("--- 4. PANNELLI (Per rilevare la chiusura) ---")]
    public GameObject researchPanel;
    public GameObject planetStatusPanel;
    [FormerlySerializedAs("spaceshipPanel")]
    public GameObject artifactsPanel;
    public GameObject hangarPanel;

    [Header("--- ICONE TEMPORANEE ---")]
    public Image energyButtonIcon;
    [Tooltip("L'icona temporanea per la prima fase (es. la fabbrica/emitter)")]
    public Sprite tutorialEmitterIcon;
    [Tooltip("L'icona originale dell'energia a cui tornare dopo il primo click")]
    public Sprite defaultEnergyIcon;

    [Header("--- TESTI FTUE (Core Loop) ---")]
    [TextArea(2, 3)] public string step1_ClickEnergy = "INIZIALIZZAZIONE SISTEMI. TOCCARE IL NUCLEO CENTRALE PER ATTIVARE IL PRIMO EMETTITORE DI NANOBOT.";
    [TextArea(2, 3)] public string step2_ClickResearch = "PRODUZIONE DI ENERGIA AVVIATA. ACCEDERE AL TERMINALE [RICERCHE] PER POTENZIARE I NANOBOT.";
    [TextArea(2, 3)] public string step3_BuyResearch = "SELEZIONA E ACQUISTA IL PRIMO POTENZIAMENTO [EFFICIENZA NANOBOT] PER INCREMENTARE LA RESA.";
    [TextArea(2, 3)] public string step4_CloseResearch = "OTTIMO. CHIUDERE IL TERMINALE RICERCHE PER TORNARE ALLA PLANCIA PRINCIPALE.";
    [TextArea(2, 3)] public string step5_HoldOverdrive = "MECCANICA SOVRACCARICO: TIENI PREMUTO IL TASTO CENTRALE PER MOLTIPLICARE IL FLUSSO. RILASCIA PRIMA DEL SURRISCALDAMENTO!";
    [TextArea(2, 3)] public string step6_ExplainLogistics = "SISTEMI DI BORDO SBLOCCATI. SEGUI GLI OBIETTIVI NELLA PLANCIA PER ESPANDERE LA RETE.";

    [Header("--- TESTI TUTORIAL CONTESTUALI (Legacy / On-Demand) ---")]
    [TextArea(2, 3)] public string context_Asteroid = "AVVISO RADAR: Rilevato frammento di asteroide in orbita! Toccalo prima che si allontani per estrarre risorse e Iridio Puro.";
    [TextArea(2, 3)] public string context_Hangar = "HANGAR SONDE: Da qui puoi assemblare e inviare sonde nello spazio per esplorare settori e recuperare antiche Teorie Fisiche.";
    [TextArea(2, 3)] public string context_Bottleneck = "ALLARME LOGISTICO: La produzione supera la capacità di trasporto! Potenzia la Logistica nel menu Ricerche per evitare dispersioni.";
    [TextArea(2, 3)] public string context_Planet = "NAVIGAZIONE PLANETARIA: Monitora il Valore di Produzione Energetica e attiva il Varco Spaziotemporale per trasferirti verso nuovi mondi.";
    [TextArea(2, 3)] public string context_Spaceship = "FLOTTA SPAZIALE: Sistema dismesso.";
    [TextArea(2, 3)] public string context_Theory = "MATRICE DELLE TEORIE: Equipaggia le teorie fisiche scoperte negli slot della matrice per ottenere bonus permanenti.";
    [TextArea(2, 3)] public string context_InfoButtons = "INFO TERMINALE: Tocca l'icona [?] presente nei pannelli per consultare in qualsiasi momento le specifiche tecniche dettagliate.";

    [Header("--- FASE 2: OBIETTIVI HUD ---")]
    [Tooltip("Secondi di attesa dopo la fine dell'intro iniziale prima di mostrare il pannello obiettivi (dà visibilità al pianeta).")]
    [SerializeField] private float initialObjectiveRevealDelay = 3f;
    [Tooltip("Sequenza obiettivi della Fase 2 mostrati nella HUD dopo il mini-FTUE iniziale.")]
    public List<TutorialObjectiveDefinition> objectives = new List<TutorialObjectiveDefinition>();
    [Tooltip("Se attivo, accredita automaticamente il premio e passa all'obiettivo successivo appena completato.")]
    public bool autoClaimObjectives = true;
    [Tooltip("Suono riprodotto al completamento di un obiettivo (campanellini).")]
    public AudioClip objectiveCompletedClip;

    [Header("--- DEBUG / TESTING ---")]
    [Tooltip("Se spuntato, disabilita del tutto il tutorial: sblocca istantaneamente tutta la UI fin dall'avvio e non avvia né il FTUE né gli obiettivi.")]
    public bool disableTutorial = false;

    // Stato runtime
    private FTUEStep _currentStep = FTUEStep.NotStarted;
    public FTUEStep CurrentStep => _currentStep;
    public bool IsFTUEActive => _currentStep != FTUEStep.NotStarted && _currentStep != FTUEStep.Completed;

    public event Action OnObjectiveStateChanged;
    public event Action OnObjectiveProgressUpdated;
    public event Action OnHintDrawerRequested;
    public event Action<TutorialObjectiveDefinition, string> OnObjectiveAutoCompleted;

    private const int FTUE_TOTAL_STEPS = 5;
    private const float FTUE_HOLD_REQUIRED_SECONDS = 3.0f;

    private Coroutine _ftueRoutine;
    private Coroutine _initialRevealDelayRoutine;
    private Coroutine _hintPulseRoutine;
    private Coroutine _asteroidAssistRoutine;
    private bool _isWaitingInitialObjectiveReveal = false;
    private MenuNotificationController _menuNotif;
    private RewardNotificationManager _rewardNotif;

    private bool _eventsBound = false;
    private bool _stationEventsBound = false;
    private bool _researchEventsBound = false;
    private bool _planetEventsBound = false;
    private bool _isEvaluatingObjectives = false;
    private bool _pendingObjectiveReevaluation = false;
    private string _lastAssistedAsteroidObjectiveId = "";
    private float _ftueHoldProgress = 0f;
    private bool _ftueCurrentStepCompletedVisual = false;
    private readonly Dictionary<FTUEStep, TutorialObjectiveDefinition> _ftueDefinitions = new Dictionary<FTUEStep, TutorialObjectiveDefinition>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        EnsureDefaultObjectivesConfigured();
    }

    private void Start()
    {
        EnsureDefaultObjectivesConfigured();

        if (disableTutorial || !enabled)
        {
            BypassAndUnlockEverything();
            return;
        }

        bool isAlreadyCompleted = CheckIfAlreadyCompleted();

        if (isAlreadyCompleted)
        {
            _currentStep = FTUEStep.Completed;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.IsFirstSession = false;
                GameManager.Instance.IsTutorialCompleted = true;
            }
            ApplyPostFTUEBaseUIVisibility(immediate: true);
            InitializeObjectivePhase();
            return;
        }

        SetupInitialFTUEState();
    }

    private void OnEnable()
    {
        TryBindRuntimeEvents();
    }

    private void Update()
    {
        // Aggancio tardivo solo finché qualche manager di scena non è ancora registrato
        if (!_eventsBound || !_stationEventsBound || !_researchEventsBound || !_planetEventsBound)
        {
            TryBindRuntimeEvents();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        UnbindRuntimeEvents();
    }

    public void EnsureDefaultObjectivesConfigured()
    {
        if (objectives == null || objectives.Count == 0)
        {
            objectives = TutorialObjectiveDefaults.CreateDefaultOnboardingObjectives();
        }
    }

    private void BypassAndUnlockEverything()
    {
        SetAllUIVisible();
        _currentStep = FTUEStep.Completed;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.IsFirstSession = false;
            GameManager.Instance.IsTutorialCompleted = true;
        }
        OnObjectiveStateChanged?.Invoke();
    }

    private bool CheckIfAlreadyCompleted()
    {
        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.IsTutorialCompleted || !GameManager.Instance.IsFirstSession || GameManager.Instance.EmitterCount > 0)
            {
                return true;
            }
        }

        SaveData save = SaveManager.Load();
        if (save != null)
        {
            if (save.isTutorialCompleted || !save.isFirstSession || save.emitterCount > 0 ||
                (!string.IsNullOrEmpty(save.lifetimeEarnings) && save.lifetimeEarnings != "0"))
            {
                return true;
            }
        }

        return false;
    }

    private void SetupInitialFTUEState()
    {
        _menuNotif = FindFirstObjectByType<MenuNotificationController>();
        _rewardNotif = FindFirstObjectByType<RewardNotificationManager>();

        if (_menuNotif != null)
        {
            _menuNotif.StopAllCoroutines();
            _menuNotif.enabled = false;
        }
        if (_rewardNotif != null) _rewardNotif.enabled = false;

        if (NotificationManager.Instance != null && NotificationManager.Instance.notificationContainer != null)
        {
            NotificationManager.Instance.notificationContainer.gameObject.SetActive(false);
        }

        HideCanvasGroup(energyButtonCanvasGroup);
        HideCanvasGroup(topHudCanvasGroup);
        HideCanvasGroup(researchButtonCanvasGroup);
        HideCanvasGroup(planetStatusCanvasGroup);
        HideCanvasGroup(artifactsButtonCanvasGroup);
        HideCanvasGroup(hangarButtonCanvasGroup);
        HideCanvasGroup(shopButtonCanvasGroup);
        HideCanvasGroup(optionsButtonCanvasGroup);

        if (energyButtonIcon != null && tutorialEmitterIcon != null)
        {
            energyButtonIcon.sprite = tutorialEmitterIcon;
        }

        OnObjectiveStateChanged?.Invoke();
    }

    /// <summary>
    /// Chiamato da IntroSequenceController al termine della sequenza iniziale cinetica.
    /// </summary>
    public void StartTutorialSequence()
    {
        if (disableTutorial || !enabled || _currentStep == FTUEStep.Completed)
        {
            if (disableTutorial || !enabled)
            {
                BypassAndUnlockEverything();
            }
            else
            {
                ApplyPostFTUEBaseUIVisibility(immediate: true);
                InitializeObjectivePhase();
            }
            return;
        }

        if (_ftueRoutine != null) StopCoroutine(_ftueRoutine);
        _ftueRoutine = StartCoroutine(FTUERoutine());
    }

    private IEnumerator InitialObjectiveRevealDelayRoutine()
    {
        yield return new WaitForSeconds(initialObjectiveRevealDelay);
        _isWaitingInitialObjectiveReveal = false;
        _initialRevealDelayRoutine = null;
        OnObjectiveStateChanged?.Invoke();
    }

    private IEnumerator FTUERoutine()
    {
        // ==========================================
        // PASSO 1: PRIMO TOCCO ENERGIA -> 1° EMITTER -> PARTICELLA -> SUPER CONDENSATORE LIV. 1
        // ==========================================
        _currentStep = FTUEStep.TapEnergy;
        _ftueCurrentStepCompletedVisual = false;
        _ftueHoldProgress = 0f;

        if (_initialRevealDelayRoutine != null) StopCoroutine(_initialRevealDelayRoutine);
        if (initialObjectiveRevealDelay > 0.01f)
        {
            _isWaitingInitialObjectiveReveal = true;
            _initialRevealDelayRoutine = StartCoroutine(InitialObjectiveRevealDelayRoutine());
        }
        else
        {
            _isWaitingInitialObjectiveReveal = false;
        }
        OnObjectiveStateChanged?.Invoke();

        yield return new WaitForSeconds(0.55f);

        yield return StartGlideRevealRoutine(energyButtonCanvasGroup, UIButtonEntranceAnimator.SlideDirection.FromBottom, 0.55f, slideDistance: 28f, delay: 0f, startScale: 0.94f);
        if (energyPulseEffect != null) energyPulseEffect.SetActive(true);

        bool tapped = false;
        void HandleInput() { tapped = true; }
        if (GameManager.Instance != null) GameManager.Instance.OnFirstInput += HandleInput;

        yield return new WaitUntil(() => tapped || (GameManager.Instance != null && GameManager.Instance.EmitterCount > 0));

        if (GameManager.Instance != null) GameManager.Instance.OnFirstInput -= HandleInput;
        if (_initialRevealDelayRoutine != null)
        {
            StopCoroutine(_initialRevealDelayRoutine);
            _initialRevealDelayRoutine = null;
        }
        _isWaitingInitialObjectiveReveal = false;
        if (energyPulseEffect != null) energyPulseEffect.SetActive(false);

        if (energyButtonIcon != null && defaultEnergyIcon != null)
        {
            energyButtonIcon.sprite = defaultEnergyIcon;
        }

        if (GameManager.Instance != null && GameManager.Instance.EmitterCount == 0)
        {
            GameManager.Instance.AddInstantEmitters(1);
        }

        _ftueCurrentStepCompletedVisual = true;
        PlayObjectiveCompletedSound();
        OnObjectiveAutoCompleted?.Invoke(GetFTUEDefinition(FTUEStep.TapEnergy), "");

        yield return StartGlideRevealRoutine(topHudCanvasGroup, UIButtonEntranceAnimator.SlideDirection.FromTop, 0.5f, slideDistance: 24f, delay: 0f, startScale: 0.98f);

        // Sequenza cinematografica sul Pianeta 1: prima particella verso il Polo Nord -> comparsa Super Condensatore Liv. 1
        bool onFirstPlanet = PlanetManager.Instance == null || PlanetManager.Instance.currentPlanetIndex == 0;
        var stationMgr = OrbitalStationManager.ActiveInstance;
        bool needsCondenserReveal = onFirstPlanet
            && stationMgr != null
            && !stationMgr.IsSuperCondenserBuilt();

        if (needsCondenserReveal && SuperCondenserController.Instance != null)
        {
            bool revealed = false;
            yield return StartCoroutine(SuperCondenserController.Instance.PlayFirstTapRevealSequence(
                () =>
                {
                    var mgr = OrbitalStationManager.ActiveInstance;
                    if (mgr != null)
                    {
                        mgr.UnlockCondenserLevel1FreeForTutorial(playRevealAnimation: false);
                    }
                    revealed = true;
                },
                preWaitSeconds: 1.0f));

            if (revealed)
            {
                yield return new WaitForSeconds(0.95f);
            }
        }
        else if (needsCondenserReveal && stationMgr != null)
        {
            stationMgr.UnlockCondenserLevel1FreeForTutorial(playRevealAnimation: true);
            yield return new WaitForSeconds(0.4f);
        }
        else
        {
            yield return new WaitForSeconds(0.4f);
        }

        // ==========================================
        // PASSO 2: APERTURA MENU RICERCHE
        // ==========================================
        _currentStep = FTUEStep.OpenResearch;
        _ftueCurrentStepCompletedVisual = false;
        OnObjectiveStateChanged?.Invoke();

        yield return new WaitForSeconds(0.35f);

        yield return StartGlideRevealRoutine(researchButtonCanvasGroup, UIButtonEntranceAnimator.SlideDirection.FromBottom, 0.45f, slideDistance: 28f, delay: 0f, startScale: 0.94f);
        if (researchPulseEffect != null) researchPulseEffect.SetActive(true);

        yield return new WaitUntil(() => researchPanel != null && researchPanel.activeInHierarchy);

        if (researchPulseEffect != null) researchPulseEffect.SetActive(false);
        yield return new WaitForSeconds(0.3f);

        // ==========================================
        // PASSO 3: ACQUISTO EFFETTIVO 1° UPGRADE
        // ==========================================
        _currentStep = FTUEStep.BuyFirstUpgrade;
        _ftueCurrentStepCompletedVisual = false;
        OnObjectiveStateChanged?.Invoke();

        bool researchPurchased = false;
        void HandleResearchBuy(ResearchItem item) { researchPurchased = true; }

        if (ResearchManager.Instance != null)
        {
            ResearchManager.Instance.OnResearchPurchased += HandleResearchBuy;
            if (ResearchManager.Instance.allResearches != null && ResearchManager.Instance.allResearches.Count > 0 && ResearchManager.Instance.allResearches[0].currentLevel > 0)
            {
                researchPurchased = true;
            }
        }

        yield return new WaitUntil(() => researchPurchased);

        if (ResearchManager.Instance != null)
            ResearchManager.Instance.OnResearchPurchased -= HandleResearchBuy;

        yield return new WaitForSeconds(0.4f);

        // ==========================================
        // PASSO 4: CHIUSURA MENU RICERCHE
        // ==========================================
        _currentStep = FTUEStep.CloseResearch;
        _ftueCurrentStepCompletedVisual = false;
        OnObjectiveStateChanged?.Invoke();

        yield return new WaitUntil(() => researchPanel == null || !researchPanel.activeInHierarchy);
        yield return new WaitForSeconds(0.4f);

        // ==========================================
        // PASSO 5: MECCANICA OVERDRIVE & CALORE (HOLD)
        // ==========================================
        _currentStep = FTUEStep.HoldOverdrive;
        _ftueCurrentStepCompletedVisual = false;
        _ftueHoldProgress = 0f;
        OnObjectiveStateChanged?.Invoke();

        if (energyPulseEffect != null) energyPulseEffect.SetActive(true);

        bool holdSuccess = false;
        float holdDuration = 0f;
        float lastReportedHoldProgress = -1f;

        while (!holdSuccess)
        {
            if (GameManager.Instance != null)
            {
                bool isPressing = GameManager.Instance.CurrentEnergyButtonState == GameManager.EnergyButtonState.RampingUp ||
                                  GameManager.Instance.CurrentEnergyButtonState == GameManager.EnergyButtonState.HoldingMax;

                if (isPressing)
                {
                    holdDuration += Time.deltaTime;
                    if (energyPulseEffect != null && energyPulseEffect.isActiveAndEnabled)
                        energyPulseEffect.SetActive(false);

                    _ftueHoldProgress = Mathf.Clamp01(holdDuration / FTUE_HOLD_REQUIRED_SECONDS);
                    if (holdDuration >= FTUE_HOLD_REQUIRED_SECONDS)
                    {
                        _ftueHoldProgress = 1f;
                        holdSuccess = true;
                    }
                }
                else
                {
                    holdDuration = 0f;
                    _ftueHoldProgress = 0f;
                }

                if (Mathf.Abs(_ftueHoldProgress - lastReportedHoldProgress) > 0.01f)
                {
                    lastReportedHoldProgress = _ftueHoldProgress;
                    OnObjectiveProgressUpdated?.Invoke();
                }
            }
            yield return null;
        }

        if (energyPulseEffect != null) energyPulseEffect.SetActive(false);
        _ftueCurrentStepCompletedVisual = true;
        PlayObjectiveCompletedSound();
        OnObjectiveAutoCompleted?.Invoke(GetFTUEDefinition(FTUEStep.HoldOverdrive), "");
        yield return new WaitForSeconds(1.0f);

        // ==========================================
        // COMPLETAMENTO FTUE -> SBLOCCO BASE + AVVIO FASE 2 A OBIETTIVI
        // ==========================================
        CompleteFTUE();
    }

    private void CompleteFTUE()
    {
        _currentStep = FTUEStep.Completed;
        ApplyPostFTUEBaseUIVisibility(immediate: false);

        if (NotificationManager.Instance != null && NotificationManager.Instance.notificationContainer != null)
        {
            NotificationManager.Instance.notificationContainer.gameObject.SetActive(true);
        }

        if (_menuNotif != null)
        {
            _menuNotif.enabled = true;
            _menuNotif.StartCoroutine("CheckRoutine");
        }

        if (_rewardNotif != null) _rewardNotif.enabled = true;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.IsTutorialCompleted = true;
            GameManager.Instance.IsIntroCompleted = true;
            GameManager.Instance.IsFirstSession = false;
            GameManager.Instance.SaveGame();
        }

        InitializeObjectivePhase();
        Debug.Log("<color=green>[TutorialManager] Mini-FTUE completato, avviata Fase 2 a Obiettivi HUD!</color>");
    }

    // ==========================================
    // FASE 2: MOTORE OBIETTIVI & SBLOCCO PROGRESSIVO HUD
    // ==========================================

    private void InitializeObjectivePhase()
    {
        TryBindRuntimeEvents();
        RefreshProgressiveHUDVisibility(immediate: false);
        EvaluateObjectives();
    }

    private void TryBindRuntimeEvents()
    {
        if (!_eventsBound && GameManager.Instance != null)
        {
            GameManager.Instance.OnEconomyUpdated += HandleProgressionSignal;
            GameManager.Instance.OnStatisticsUpdated += HandleProgressionSignal;
            DroneManager.OnTheoriesVisualStateChanged += HandleProgressionSignal;
            _eventsBound = true;
        }

        if (!_researchEventsBound && ResearchManager.Instance != null)
        {
            ResearchManager.Instance.OnResearchPurchased += HandleResearchPurchasedSignal;
            _researchEventsBound = true;
        }

        if (!_stationEventsBound && OrbitalStationManager.ActiveInstance != null)
        {
            OrbitalStationManager.ActiveInstance.OnConstructionStarted += HandleConstructionStartedSignal;
            OrbitalStationManager.ActiveInstance.OnConstructionCompleted += HandleConstructionCompletedSignal;
            _stationEventsBound = true;
        }

        if (!_planetEventsBound && PlanetManager.Instance != null)
        {
            PlanetManager.Instance.OnTravelStarted += HandleProgressionSignal;
            PlanetManager.Instance.OnPlanetChanged += HandlePlanetChangedSignal;
            _planetEventsBound = true;
        }
    }

    private void UnbindRuntimeEvents()
    {
        if (_eventsBound && GameManager.Instance != null)
        {
            GameManager.Instance.OnEconomyUpdated -= HandleProgressionSignal;
            GameManager.Instance.OnStatisticsUpdated -= HandleProgressionSignal;
        }
        DroneManager.OnTheoriesVisualStateChanged -= HandleProgressionSignal;
        _eventsBound = false;

        if (_researchEventsBound && ResearchManager.Instance != null)
        {
            ResearchManager.Instance.OnResearchPurchased -= HandleResearchPurchasedSignal;
        }
        _researchEventsBound = false;

        if (_stationEventsBound && OrbitalStationManager.ActiveInstance != null)
        {
            OrbitalStationManager.ActiveInstance.OnConstructionStarted -= HandleConstructionStartedSignal;
            OrbitalStationManager.ActiveInstance.OnConstructionCompleted -= HandleConstructionCompletedSignal;
        }
        _stationEventsBound = false;

        if (_planetEventsBound && PlanetManager.Instance != null)
        {
            PlanetManager.Instance.OnTravelStarted -= HandleProgressionSignal;
            PlanetManager.Instance.OnPlanetChanged -= HandlePlanetChangedSignal;
        }
        _planetEventsBound = false;
    }

    private void HandleProgressionSignal()
    {
        if (_currentStep != FTUEStep.Completed || disableTutorial || !enabled) return;
        RefreshProgressiveHUDVisibility(immediate: false);
        EvaluateObjectives();
    }

    private void HandleResearchPurchasedSignal(ResearchItem _) => HandleProgressionSignal();
    private void HandleConstructionStartedSignal(StationConstructionJob _) => HandleProgressionSignal();
    private void HandleConstructionCompletedSignal(StationPieceItem _) => HandleProgressionSignal();

    private void HandlePlanetChangedSignal()
    {
        if (_currentStep != FTUEStep.Completed || disableTutorial || !enabled) return;
        RefreshProgressiveHUDVisibility(immediate: false);
        EvaluateObjectives();
    }

    public TutorialObjectiveSnapshot GetCurrentObjectiveSnapshot()
    {
        EnsureDefaultObjectivesConfigured();

        if (disableTutorial || !enabled || _currentStep == FTUEStep.NotStarted || _isWaitingInitialObjectiveReveal)
        {
            return new TutorialObjectiveSnapshot
            {
                isVisible = false,
                isTrackCompleted = GameManager.Instance != null && GameManager.Instance.IsObjectiveTrackCompleted,
                totalSteps = objectives.Count
            };
        }

        if (IsFTUEActive)
        {
            return BuildFTUESnapshot();
        }

        if (GameManager.Instance == null)
        {
            return new TutorialObjectiveSnapshot
            {
                isVisible = false,
                isTrackCompleted = false,
                totalSteps = objectives.Count
            };
        }

        if (GameManager.Instance.IsObjectiveTrackCompleted || objectives.Count == 0)
        {
            return new TutorialObjectiveSnapshot
            {
                isVisible = false,
                isTrackCompleted = true,
                stepIndex = objectives.Count,
                totalSteps = objectives.Count
            };
        }

        int idx = Mathf.Clamp(GameManager.Instance.CurrentObjectiveIndex, 0, objectives.Count - 1);
        TutorialObjectiveDefinition def = objectives[idx];
        EvaluateObjectiveProgress(def, out int current, out int target, out bool underConstruction);

        bool completed = current >= target
            || (GameManager.Instance.CompletedObjectiveIds != null && GameManager.Instance.CompletedObjectiveIds.Contains(def.id));
        bool claimed = GameManager.Instance.ClaimedObjectiveIds != null && GameManager.Instance.ClaimedObjectiveIds.Contains(def.id);

        int clampedCurrent = Mathf.Min(current, target);
        int safeTarget = Mathf.Max(1, target);
        bool pendingClaim = completed && !claimed;

        string progressLabel;
        if (pendingClaim)
            progressLabel = "COMPLETATO";
        else if (underConstruction)
            progressLabel = "IN COSTRUZIONE...";
        else
            progressLabel = $"{clampedCurrent}/{safeTarget}";

        return new TutorialObjectiveSnapshot
        {
            isVisible = true,
            isTrackCompleted = false,
            isFTUEPhase = false,
            stepCategoryLabel = $"OBIETTIVO {idx + 1}/{objectives.Count}",
            stepIndex = idx,
            totalSteps = objectives.Count,
            currentObjective = def,
            currentProgress = clampedCurrent,
            targetProgress = safeTarget,
            progressRatio = pendingClaim ? 1f : Mathf.Clamp01((float)clampedCurrent / safeTarget),
            progressLabel = progressLabel,
            isUnderConstruction = underConstruction,
            isCompletedPendingClaim = pendingClaim,
            formattedReward = FormatRewardDisplay(def),
            hintText = def.terminalHint ?? "",
            autoOpenHintDrawer = false
        };
    }

    private TutorialObjectiveSnapshot BuildFTUESnapshot()
    {
        int ftueIdx = GetFTUEStepIndex(_currentStep);
        TutorialObjectiveDefinition def = GetFTUEDefinition(_currentStep);
        bool hintsEnabled = GameManager.Instance == null || GameManager.Instance.AreTutorialHintsEnabled;

        float ratio;
        int cur;
        int tgt = 1;
        string progressLabel;

        if (_currentStep == FTUEStep.HoldOverdrive)
        {
            ratio = _ftueCurrentStepCompletedVisual ? 1f : Mathf.Clamp01(_ftueHoldProgress);
            cur = _ftueCurrentStepCompletedVisual ? 1 : 0;
            if (_ftueCurrentStepCompletedVisual)
            {
                progressLabel = "COMPLETATO";
            }
            else if (ratio > 0.01f)
            {
                progressLabel = $"{Mathf.RoundToInt(ratio * 100f)}%";
            }
            else
            {
                progressLabel = "TIENI PREMUTO";
            }
        }
        else
        {
            cur = _ftueCurrentStepCompletedVisual ? 1 : 0;
            ratio = cur;
            progressLabel = _ftueCurrentStepCompletedVisual ? "COMPLETATO" : "0/1";
        }

        return new TutorialObjectiveSnapshot
        {
            isVisible = true,
            isTrackCompleted = false,
            isFTUEPhase = true,
            stepCategoryLabel = $"CALIBRAZIONE {ftueIdx + 1}/{FTUE_TOTAL_STEPS}",
            stepIndex = ftueIdx,
            totalSteps = FTUE_TOTAL_STEPS,
            currentObjective = def,
            currentProgress = cur,
            targetProgress = tgt,
            progressRatio = ratio,
            progressLabel = progressLabel,
            isUnderConstruction = false,
            isCompletedPendingClaim = false,
            formattedReward = def.rewardLabel ?? "",
            hintText = def.terminalHint ?? "",
            autoOpenHintDrawer = hintsEnabled
        };
    }

    private int GetFTUEStepIndex(FTUEStep step)
    {
        switch (step)
        {
            case FTUEStep.TapEnergy: return 0;
            case FTUEStep.OpenResearch: return 1;
            case FTUEStep.BuyFirstUpgrade: return 2;
            case FTUEStep.CloseResearch: return 3;
            case FTUEStep.HoldOverdrive: return 4;
            default: return 0;
        }
    }

    private TutorialObjectiveDefinition GetFTUEDefinition(FTUEStep step)
    {
        if (!_ftueDefinitions.TryGetValue(step, out var def) || def == null)
        {
            def = new TutorialObjectiveDefinition();
            _ftueDefinitions[step] = def;
        }

        switch (step)
        {
            case FTUEStep.TapEnergy:
                def.id = "ftue_tap_energy";
                def.hudTitle = "Attiva il Nucleo Centrale";
                def.terminalHint = step1_ClickEnergy;
                def.rewardLabel = "Super Condensatore";
                def.highlightTarget = TutorialHighlightTarget.EnergyButton;
                break;

            case FTUEStep.OpenResearch:
                def.id = "ftue_open_research";
                def.hudTitle = "Apri il Terminale Ricerche";
                def.terminalHint = step2_ClickResearch;
                def.rewardLabel = "Accesso Upgrade";
                def.highlightTarget = TutorialHighlightTarget.ResearchTab;
                break;

            case FTUEStep.BuyFirstUpgrade:
                def.id = "ftue_buy_upgrade";
                def.hudTitle = "Acquista Efficienza Nanobot";
                def.terminalHint = step3_BuyResearch;
                def.rewardLabel = "+Resa Energia";
                def.highlightTarget = TutorialHighlightTarget.ResearchTab;
                break;

            case FTUEStep.CloseResearch:
                def.id = "ftue_close_research";
                def.hudTitle = "Torna alla Plancia Principale";
                def.terminalHint = step4_CloseResearch;
                def.rewardLabel = "Sovraccarico";
                def.highlightTarget = TutorialHighlightTarget.None;
                break;

            case FTUEStep.HoldOverdrive:
                def.id = "ftue_hold_overdrive";
                def.hudTitle = "Attiva Sovraccarico (Tieni Premuto)";
                def.terminalHint = step5_HoldOverdrive;
                def.rewardLabel = "Sistemi Sbloccati";
                def.highlightTarget = TutorialHighlightTarget.EnergyButton;
                break;
        }

        return def;
    }

    public void EvaluateObjectives()
    {
        if (disableTutorial || !enabled || _currentStep != FTUEStep.Completed || GameManager.Instance == null)
        {
            OnObjectiveStateChanged?.Invoke();
            return;
        }

        if (_isEvaluatingObjectives)
        {
            _pendingObjectiveReevaluation = true;
            return;
        }

        _isEvaluatingObjectives = true;
        try
        {
            EnsureDefaultObjectivesConfigured();

            do
            {
                _pendingObjectiveReevaluation = false;

                if (GameManager.Instance.IsObjectiveTrackCompleted || objectives.Count == 0)
                {
                    GameManager.Instance.IsObjectiveTrackCompleted = true;
                    OnObjectiveStateChanged?.Invoke();
                    return;
                }

                // Avanza automaticamente oltre eventuali obiettivi già riscossi
                while (GameManager.Instance.CurrentObjectiveIndex < objectives.Count)
                {
                    var cur = objectives[GameManager.Instance.CurrentObjectiveIndex];
                    if (GameManager.Instance.ClaimedObjectiveIds != null && GameManager.Instance.ClaimedObjectiveIds.Contains(cur.id))
                    {
                        GameManager.Instance.CurrentObjectiveIndex++;
                    }
                    else
                    {
                        break;
                    }
                }

                if (GameManager.Instance.CurrentObjectiveIndex >= objectives.Count)
                {
                    GameManager.Instance.IsObjectiveTrackCompleted = true;
                    RefreshProgressiveHUDVisibility(immediate: false);
                    OnObjectiveStateChanged?.Invoke();
                    return;
                }

                TutorialObjectiveDefinition activeDef = objectives[GameManager.Instance.CurrentObjectiveIndex];
                EvaluateObjectiveProgress(activeDef, out int current, out int target, out _);
                bool isMet = current >= target;

                if (isMet)
                {
                    if (GameManager.Instance.CompletedObjectiveIds != null && !GameManager.Instance.CompletedObjectiveIds.Contains(activeDef.id))
                    {
                        GameManager.Instance.CompletedObjectiveIds.Add(activeDef.id);
                    }

                    if ((autoClaimObjectives || activeDef.autoAdvanceWithoutClaim) && TryClaimObjectiveInternal())
                    {
                        _pendingObjectiveReevaluation = true;
                        continue;
                    }
                }
                else if (activeDef.objectiveType == TutorialObjectiveType.DestroyAsteroids &&
                         _lastAssistedAsteroidObjectiveId != activeDef.id)
                {
                    _lastAssistedAsteroidObjectiveId = activeDef.id;
                    TriggerAssistedTutorialAsteroidSpawn();
                }

                OnObjectiveStateChanged?.Invoke();
            }
            while (_pendingObjectiveReevaluation);
        }
        finally
        {
            _isEvaluatingObjectives = false;
            _pendingObjectiveReevaluation = false;
        }
    }

    public bool ClaimCurrentObjectiveReward()
    {
        if (_isEvaluatingObjectives)
        {
            return TryClaimObjectiveInternal();
        }

        bool claimed;
        _isEvaluatingObjectives = true;
        try
        {
            claimed = TryClaimObjectiveInternal();
        }
        finally
        {
            _isEvaluatingObjectives = false;
        }

        if (claimed || _pendingObjectiveReevaluation)
        {
            _pendingObjectiveReevaluation = false;
            EvaluateObjectives();
        }

        return claimed;
    }

    private bool TryClaimObjectiveInternal()
    {
        if (GameManager.Instance == null || disableTutorial || !enabled) return false;
        EnsureDefaultObjectivesConfigured();

        if (GameManager.Instance.IsObjectiveTrackCompleted) return false;
        int idx = GameManager.Instance.CurrentObjectiveIndex;
        if (idx < 0 || idx >= objectives.Count) return false;

        TutorialObjectiveDefinition def = objectives[idx];
        EvaluateObjectiveProgress(def, out int current, out int target, out _);
        bool isCompleted = current >= target
            || (GameManager.Instance.CompletedObjectiveIds != null && GameManager.Instance.CompletedObjectiveIds.Contains(def.id));
        if (!isCompleted) return false;

        if (GameManager.Instance.ClaimedObjectiveIds != null && GameManager.Instance.ClaimedObjectiveIds.Contains(def.id))
        {
            return false;
        }

        // Aggiorna stato e indice prima di accreditare la ricompensa: i metodi di accredito
        // emettono eventi sincroni (es. OnEconomyUpdated) che altrimenti rientrerebbero sullo stesso obiettivo.
        if (GameManager.Instance.CompletedObjectiveIds != null && !GameManager.Instance.CompletedObjectiveIds.Contains(def.id))
        {
            GameManager.Instance.CompletedObjectiveIds.Add(def.id);
        }
        if (GameManager.Instance.ClaimedObjectiveIds != null)
        {
            GameManager.Instance.ClaimedObjectiveIds.Add(def.id);
        }

        GameManager.Instance.CurrentObjectiveIndex = idx + 1;
        if (GameManager.Instance.CurrentObjectiveIndex >= objectives.Count)
        {
            GameManager.Instance.IsObjectiveTrackCompleted = true;
        }

        GrantObjectiveReward(def);

        PlayObjectiveCompletedSound();

        StopActiveHintPulse();
        RefreshProgressiveHUDVisibility(immediate: false);

        if (GameManager.Instance.IsGameFullyLoaded)
        {
            GameManager.Instance.SaveGame();
        }

        OnObjectiveAutoCompleted?.Invoke(def, FormatRewardDisplay(def));
        return true;
    }

    private void PlayObjectiveCompletedSound()
    {
        if (AudioManager.Instance == null) return;

        if (objectiveCompletedClip == null)
        {
            objectiveCompletedClip = Resources.Load<AudioClip>("Audio/SFX/858115__bassimat__crystal-bell-bb4");
        }

        if (objectiveCompletedClip != null)
        {
            AudioManager.Instance.PlaySFX(objectiveCompletedClip, AudioManager.SFXCategory.ObjectiveBell, 1.0f, 0.03f);
        }
        else
        {
            AudioManager.Instance.PlayMenuWindChime(AudioManager.Instance.GetCategoryVolumeMultiplier(AudioManager.SFXCategory.ObjectiveBell));
        }
    }

    public void TriggerCurrentObjectiveHint(bool requestDrawerOpen = false)
    {
        if (disableTutorial || !enabled) return;
        TutorialObjectiveSnapshot snap = GetCurrentObjectiveSnapshot();
        if (!snap.isVisible || snap.currentObjective == null) return;

        PulseTargetForObjective(snap.currentObjective.highlightTarget);

        if (requestDrawerOpen)
        {
            OnHintDrawerRequested?.Invoke();
        }
    }

    private void GrantObjectiveReward(TutorialObjectiveDefinition def)
    {
        if (def == null || GameManager.Instance == null) return;

        switch (def.rewardType)
        {
            case TutorialRewardType.InstantCooldown:
                GameManager.Instance.CoolDownTemperatureInstant();
                break;

            case TutorialRewardType.DynamicEnergy:
                BigDouble energyAmount = ComputeDynamicEnergyReward(def);
                if (energyAmount > 0)
                {
                    GameManager.Instance.AddEnergy(energyAmount);
                }
                break;

            case TutorialRewardType.PureIridium:
                if (def.rewardAmount > 0)
                {
                    GameManager.Instance.AddPureIridium(new BigDouble(def.rewardAmount));
                }
                break;

            case TutorialRewardType.SampleTheoryData:
                if (DroneManager.Instance != null && def.rewardAmount > 0)
                {
                    DroneManager.Instance.GrantSampleTheoryData(Mathf.RoundToInt((float)def.rewardAmount));
                }
                break;
        }
    }

    public BigDouble ComputeDynamicEnergyReward(TutorialObjectiveDefinition def)
    {
        if (def == null) return 0;
        BigDouble income = GameManager.Instance != null ? GameManager.Instance.EffectiveIncomePerSec : 0;
        BigDouble scaled = income * System.Math.Max(0.0, def.rewardAmount);
        BigDouble floor = def.minimumEnergyReward > 0 ? new BigDouble(def.minimumEnergyReward) : BigDouble.Zero;
        return BigDouble.Max(floor, scaled);
    }

    private string FormatRewardDisplay(TutorialObjectiveDefinition def)
    {
        if (def == null) return "";
        switch (def.rewardType)
        {
            case TutorialRewardType.DynamicEnergy:
                return $"+{NumberFormatter.Format(ComputeDynamicEnergyReward(def))} Energia";
            default:
                return def.rewardLabel ?? "";
        }
    }

    public void EvaluateObjectiveProgress(TutorialObjectiveDefinition def, out int current, out int target, out bool isUnderConstruction)
    {
        current = 0;
        target = def != null ? Mathf.Max(1, def.targetCount) : 1;
        isUnderConstruction = false;
        if (def == null || GameManager.Instance == null) return;

        switch (def.objectiveType)
        {
            case TutorialObjectiveType.ReachEmitters:
                current = GameManager.Instance.EmitterCount;
                break;

            case TutorialObjectiveType.BuyLogisticsResearch:
                current = CountLogisticsResearchesPurchased();
                break;

            case TutorialObjectiveType.BuildStationModule:
                var stationMgr = OrbitalStationManager.ActiveInstance;
                if (stationMgr != null && !string.IsNullOrEmpty(def.targetPieceId))
                {
                    current = stationMgr.GetPieceLevel(def.targetPieceId);
                    isUnderConstruction = current < target && stationMgr.IsPieceUnderConstruction(def.targetPieceId);
                }
                break;

            case TutorialObjectiveType.DestroyAsteroids:
                current = GameManager.Instance.AsteroidsDestroyed;
                break;

            case TutorialObjectiveType.LaunchProbe:
                int sent = GameManager.Instance.ProbesSent;
                int active = DroneManager.Instance != null && DroneManager.Instance.activeDrones != null
                    ? DroneManager.Instance.activeDrones.Count
                    : 0;
                current = Mathf.Max(sent, active);
                break;

            case TutorialObjectiveType.UpgradeAndEquipTheory:
                current = (DroneManager.Instance != null && DroneManager.Instance.HasAnyEquippedAndUpgradedTheory()) ? 1 : 0;
                break;

            case TutorialObjectiveType.StartPlanetTravelOrReachPlanet:
                if (PlanetManager.Instance != null)
                {
                    bool reachedOrStarted = PlanetManager.Instance.currentPlanetIndex >= 1
                        || PlanetManager.Instance.isPreparingForLaunch
                        || PlanetManager.Instance.isTraveling
                        || (InterplanetaryTransitManager.Instance != null && InterplanetaryTransitManager.Instance.InTransit);
                    current = reachedOrStarted ? 1 : 0;
                }
                break;
        }
    }

    private int CountLogisticsResearchesPurchased()
    {
        int totalLevels = 0;
        if (ResearchManager.Instance != null && ResearchManager.Instance.allResearches != null)
        {
            var list = ResearchManager.Instance.allResearches;
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                if (item != null &&
                    (item.target == ResearchTarget.LogisticsCapacity || item.target == ResearchTarget.ProductionAndLogistics) &&
                    item.currentLevel > 0)
                {
                    totalLevels += item.currentLevel;
                }
            }
        }

        if (totalLevels == 0 && GameManager.Instance != null)
        {
            if (GameManager.Instance.LogisticsResearchBonus > 0 || GameManager.Instance.LogisticsMultiplier > 1)
            {
                totalLevels = 1;
            }
        }
        return totalLevels;
    }

    private void TriggerAssistedTutorialAsteroidSpawn()
    {
        if (!gameObject.activeInHierarchy) return;
        if (_asteroidAssistRoutine != null) StopCoroutine(_asteroidAssistRoutine);
        _asteroidAssistRoutine = StartCoroutine(AssistedAsteroidSpawnRoutine());
    }

    private IEnumerator AssistedAsteroidSpawnRoutine()
    {
        yield return new WaitForSeconds(0.9f);
        AsteroidManager asteroidMgr = FindFirstObjectByType<AsteroidManager>();
        if (asteroidMgr != null && !asteroidMgr.HasActiveAsteroids)
        {
            asteroidMgr.ForceSpawnTutorialAsteroid();
        }
        _asteroidAssistRoutine = null;
    }

    // ==========================================
    // SBLOCCO PROGRESSIVO BOTTONI HUD
    // ==========================================

    public bool IsHangarFeatureUnlocked()
    {
        if (disableTutorial || !enabled) return true;
        if (GameManager.Instance != null && GameManager.Instance.IsObjectiveTrackCompleted) return true;
        if (PlanetManager.Instance != null && PlanetManager.Instance.currentPlanetIndex > 0) return true;
        if (OrbitalStationManager.ActiveInstance != null && OrbitalStationManager.ActiveInstance.GetPieceLevel("probe_dock") >= 1) return true;
        if (GameManager.Instance != null && GameManager.Instance.ProbesSent > 0) return true;
        return false;
    }

    public bool IsArtifactsFeatureUnlocked()
    {
        if (disableTutorial || !enabled) return true;
        if (GameManager.Instance != null && GameManager.Instance.IsObjectiveTrackCompleted) return true;
        if (PlanetManager.Instance != null && PlanetManager.Instance.currentPlanetIndex > 0) return true;
        if (DroneManager.Instance != null && DroneManager.Instance.HasAnyTheoryDataOrUnlocked()) return true;
        if (OrbitalStationManager.ActiveInstance != null && OrbitalStationManager.ActiveInstance.GetPieceLevel("mod_astrolabe") >= 1) return true;
        if (GameManager.Instance != null && GameManager.Instance.ClaimedObjectiveIds != null && GameManager.Instance.ClaimedObjectiveIds.Contains("obj_probe_1")) return true;
        return false;
    }

    public bool IsPlanetStatusFeatureUnlocked()
    {
        if (disableTutorial || !enabled) return true;
        if (GameManager.Instance != null && GameManager.Instance.IsObjectiveTrackCompleted) return true;
        if (PlanetManager.Instance != null && PlanetManager.Instance.currentPlanetIndex > 0) return true;
        if (OrbitalStationManager.ActiveInstance != null && OrbitalStationManager.ActiveInstance.GetPieceLevel("orbital_ring") >= 1) return true;
        if (GameManager.Instance != null && GameManager.Instance.ClaimedObjectiveIds != null && GameManager.Instance.ClaimedObjectiveIds.Contains("obj_ring_1")) return true;
        return false;
    }

    private void ApplyPostFTUEBaseUIVisibility(bool immediate)
    {
        if (immediate)
        {
            SetVisible(energyButtonCanvasGroup);
            SetVisible(topHudCanvasGroup);
            SetVisible(researchButtonCanvasGroup);
            SetVisible(shopButtonCanvasGroup);
            SetVisible(optionsButtonCanvasGroup);
        }
        else
        {
            SetVisible(energyButtonCanvasGroup);
            SetVisible(topHudCanvasGroup);
            SetVisible(researchButtonCanvasGroup);
            if (shopButtonCanvasGroup != null && shopButtonCanvasGroup.alpha < 0.99f)
                StartGlideReveal(shopButtonCanvasGroup, UIButtonEntranceAnimator.SlideDirection.FromBottom, 0.45f, slideDistance: 28f, delay: 0f, startScale: 0.94f);
            else
                SetVisible(shopButtonCanvasGroup);

            if (optionsButtonCanvasGroup != null && optionsButtonCanvasGroup.alpha < 0.99f)
                StartGlideReveal(optionsButtonCanvasGroup, UIButtonEntranceAnimator.SlideDirection.Auto, 0.45f, slideDistance: 26f, delay: 0.06f, startScale: 0.94f);
            else
                SetVisible(optionsButtonCanvasGroup);
        }

        if (energyButtonIcon != null && defaultEnergyIcon != null)
        {
            energyButtonIcon.sprite = defaultEnergyIcon;
        }

        RefreshProgressiveHUDVisibility(immediate);
    }

    public void RefreshProgressiveHUDVisibility(bool immediate = false)
    {
        if (disableTutorial || !enabled)
        {
            SetAllUIVisible();
            return;
        }

        if (_currentStep != FTUEStep.Completed) return;
        if (PlanetOrbitCamera.Instance != null && PlanetOrbitCamera.Instance.IsInTransitMode) return;

        ApplyCanvasVisibilityState(hangarButtonCanvasGroup, IsHangarFeatureUnlocked(), immediate, UIButtonEntranceAnimator.SlideDirection.FromBottom);
        ApplyCanvasVisibilityState(artifactsButtonCanvasGroup, IsArtifactsFeatureUnlocked(), immediate, UIButtonEntranceAnimator.SlideDirection.FromBottom);
        ApplyCanvasVisibilityState(planetStatusCanvasGroup, IsPlanetStatusFeatureUnlocked(), immediate, UIButtonEntranceAnimator.SlideDirection.FromTop);
    }

    private void ApplyCanvasVisibilityState(CanvasGroup cg, bool visible, bool immediate, UIButtonEntranceAnimator.SlideDirection direction = UIButtonEntranceAnimator.SlideDirection.Auto)
    {
        if (cg == null) return;

        if (!visible)
        {
            HideCanvasGroup(cg);
            return;
        }

        if (immediate || !gameObject.activeInHierarchy)
        {
            SetVisible(cg);
        }
        else if (cg.alpha < 0.99f)
        {
            float dist = direction == UIButtonEntranceAnimator.SlideDirection.FromTop ? 24f : 28f;
            StartGlideReveal(cg, direction, 0.42f, slideDistance: dist, delay: 0f, startScale: 0.94f);
        }
        else
        {
            SetVisible(cg);
        }
    }

    private void PulseTargetForObjective(TutorialHighlightTarget target)
    {
        StopActiveHintPulse();
        AttentionPulseEffect pulse = null;
        switch (target)
        {
            case TutorialHighlightTarget.EnergyButton:
                pulse = energyPulseEffect;
                break;
            case TutorialHighlightTarget.ResearchTab:
            case TutorialHighlightTarget.StationTab:
                pulse = researchPulseEffect;
                break;
            case TutorialHighlightTarget.HangarButton:
                pulse = IsHangarFeatureUnlocked() ? hangarPulseEffect : researchPulseEffect;
                break;
            case TutorialHighlightTarget.ArtifactsButton:
                pulse = IsArtifactsFeatureUnlocked() ? artifactsPulseEffect : hangarPulseEffect;
                break;
            case TutorialHighlightTarget.PlanetStatusButton:
                pulse = IsPlanetStatusFeatureUnlocked() ? planetPulseEffect : researchPulseEffect;
                break;
        }

        if (pulse != null && gameObject.activeInHierarchy)
        {
            _hintPulseRoutine = StartCoroutine(TemporaryPulseRoutine(pulse, 3.5f));
        }
    }

    private IEnumerator TemporaryPulseRoutine(AttentionPulseEffect pulse, float duration)
    {
        pulse.SetActive(true);
        yield return new WaitForSeconds(duration);
        if (pulse != null) pulse.SetActive(false);
        _hintPulseRoutine = null;
    }

    private void StopActiveHintPulse()
    {
        if (_hintPulseRoutine != null)
        {
            StopCoroutine(_hintPulseRoutine);
            _hintPulseRoutine = null;
        }
        if (energyPulseEffect != null) energyPulseEffect.SetActive(false);
        if (researchPulseEffect != null) researchPulseEffect.SetActive(false);
        if (planetPulseEffect != null) planetPulseEffect.SetActive(false);
        if (artifactsPulseEffect != null) artifactsPulseEffect.SetActive(false);
        if (hangarPulseEffect != null) hangarPulseEffect.SetActive(false);
    }

    // ==========================================
    // METODI CONTESTUALI DISATTIVATI (NO SPAM AUTOMATICO)
    // ==========================================

    public void NotifyAsteroidSpawned() { }
    public void NotifyHangarOpened() { }
    public void NotifyBottleneckReached() { }
    public void NotifyPlanetOpened() { }
    public void NotifySpaceshipOpened() { }
    public void NotifyTheoryDiscovered() { }
    public void NotifyInfoButtonUsed() { }

    // ==========================================
    // IMPOSTAZIONI & OPZIONI
    // ==========================================

    public void SetHintsEnabled(bool enabled)
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.AreTutorialHintsEnabled = enabled;
            GameManager.Instance.SaveGame();
        }
        OnObjectiveStateChanged?.Invoke();
    }

    public void ResetContextualTutorials()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.TutContextAsteroid = false;
            GameManager.Instance.TutContextHangar = false;
            GameManager.Instance.TutContextBottleneck = false;
            GameManager.Instance.TutContextPlanet = false;
            GameManager.Instance.TutContextTheory = false;
            GameManager.Instance.TutContextInfoButtons = false;
            GameManager.Instance.AreTutorialHintsEnabled = true;
            GameManager.Instance.SaveGame();
        }
        _lastAssistedAsteroidObjectiveId = "";
        TriggerCurrentObjectiveHint(requestDrawerOpen: true);
        Debug.Log("<color=cyan>[TutorialManager] Suggerimenti obiettivo ripristinati!</color>");
    }

    // ==========================================
    // UTILITY GRAFICHE
    // ==========================================

    private sealed class RevealAnimState
    {
        public Coroutine Coroutine;
        public UIButtonEntranceAnimator.SlideState SlideState;
        public Vector3 BaseScale;
    }

    private readonly Dictionary<CanvasGroup, RevealAnimState> _activeRevealAnims = new Dictionary<CanvasGroup, RevealAnimState>();

    private void CancelAndRestoreReveal(CanvasGroup cg)
    {
        if (cg == null) return;
        if (_activeRevealAnims.TryGetValue(cg, out RevealAnimState state))
        {
            if (state.Coroutine != null) StopCoroutine(state.Coroutine);
            state.SlideState?.Restore();
            cg.transform.localScale = state.BaseScale;
            _activeRevealAnims.Remove(cg);
        }
    }

    private void StartGlideReveal(CanvasGroup cg, UIButtonEntranceAnimator.SlideDirection direction, float duration, float slideDistance = 28f, float delay = 0f, float startScale = 0.94f)
    {
        if (cg == null) return;
        if (!gameObject.activeInHierarchy)
        {
            SetVisible(cg);
            return;
        }

        if (_activeRevealAnims.ContainsKey(cg)) return;

        RectTransform rt = cg.transform as RectTransform;
        if (rt == null)
        {
            StartCoroutine(FadeCanvasGroup(cg, cg.alpha, 1f, duration));
            return;
        }

        RevealAnimState state = new RevealAnimState
        {
            SlideState = new UIButtonEntranceAnimator.SlideState(rt),
            BaseScale = rt.localScale.sqrMagnitude > 0.001f ? rt.localScale : Vector3.one
        };
        _activeRevealAnims[cg] = state;
        state.Coroutine = StartCoroutine(GlideRevealWorker(cg, rt, state, direction, duration, slideDistance, delay, startScale));
    }

    private IEnumerator StartGlideRevealRoutine(CanvasGroup cg, UIButtonEntranceAnimator.SlideDirection direction, float duration, float slideDistance = 28f, float delay = 0f, float startScale = 0.94f)
    {
        if (cg == null) yield break;
        StartGlideReveal(cg, direction, duration, slideDistance, delay, startScale);
        if (_activeRevealAnims.TryGetValue(cg, out RevealAnimState state) && state.Coroutine != null)
        {
            yield return state.Coroutine;
        }
    }

    private IEnumerator GlideRevealWorker(
        CanvasGroup cg,
        RectTransform rt,
        RevealAnimState state,
        UIButtonEntranceAnimator.SlideDirection direction,
        float duration,
        float slideDistance,
        float delay,
        float startScale)
    {
        yield return UIButtonEntranceAnimator.GlideAndFadeInRoutine(
            rt,
            cg,
            state.BaseScale,
            direction,
            slideDistance: slideDistance,
            duration: duration,
            fadePortion: 0.62f,
            startScale: startScale,
            delay: delay,
            waitOneFrameForLayout: true,
            secondaryFadeGroup: null,
            secondaryFadeDelay: 0f,
            manageInteractable: true,
            externalState: state.SlideState);

        if (_activeRevealAnims.TryGetValue(cg, out RevealAnimState current) && current == state)
        {
            _activeRevealAnims.Remove(cg);
        }
    }

    private void HideCanvasGroup(CanvasGroup cg)
    {
        if (cg != null)
        {
            CancelAndRestoreReveal(cg);
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }
    }

    private IEnumerator FadeCanvasGroup(CanvasGroup cg, float start, float end, float duration)
    {
        if (cg == null) yield break;
        if (end > 0f)
        {
            cg.interactable = true;
            cg.blocksRaycasts = true;
        }

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            cg.alpha = Mathf.Lerp(start, end, timer / duration);
            yield return null;
        }
        cg.alpha = end;
        if (end <= 0f)
        {
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }
    }

    public void SetAllUIVisible()
    {
        SetVisible(energyButtonCanvasGroup);
        SetVisible(topHudCanvasGroup);
        SetVisible(researchButtonCanvasGroup);
        SetVisible(planetStatusCanvasGroup);
        SetVisible(artifactsButtonCanvasGroup);
        SetVisible(hangarButtonCanvasGroup);
        SetVisible(shopButtonCanvasGroup);
        SetVisible(optionsButtonCanvasGroup);

        if (energyButtonIcon != null && defaultEnergyIcon != null)
        {
            energyButtonIcon.sprite = defaultEnergyIcon;
        }
    }

    private void SetVisible(CanvasGroup cg)
    {
        if (cg != null)
        {
            CancelAndRestoreReveal(cg);
            cg.alpha = 1f;
            cg.interactable = true;
            cg.blocksRaycasts = true;
        }
    }
}
